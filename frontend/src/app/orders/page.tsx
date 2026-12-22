'use client'

import { useCallback, useEffect, useState, type FormEvent } from 'react'
import { ErrorText } from '@/components/Shell'
import { api } from '@/lib/api'
import { useSession } from '@/lib/session'
import type { Order, OrderStatus, Product, Requirement } from '@/lib/types'
import { ACTION_LABEL, STATUS_LABEL, availableActions, canPlan, isOverdue, type OrderAction } from '@/lib/workflow'

const BADGE: Record<OrderStatus, string> = {
  Draft: 'bg-slate-100 text-slate-700 dark:bg-slate-800 dark:text-slate-300',
  Released: 'bg-amber-100 text-amber-800',
  InProgress: 'bg-sky-100 text-sky-800',
  Completed: 'bg-teal-100 text-teal-800',
  Cancelled: 'bg-slate-100 text-slate-400 line-through dark:bg-slate-800',
}

export default function OrdersPage() {
  const { user } = useSession()
  const [orders, setOrders] = useState<Order[]>([])
  const [products, setProducts] = useState<Product[]>([])
  const [filter, setFilter] = useState<OrderStatus | ''>('')
  const [error, setError] = useState('')
  const [preview, setPreview] = useState<{ code: string; rows: Requirement[] } | null>(null)

  const load = useCallback(() => {
    api.orders(filter || undefined).then(setOrders).catch((e) => setError(e.message))
  }, [filter])
  useEffect(load, [load])
  useEffect(() => {
    api.products().then(setProducts).catch(() => setProducts([]))
  }, [])

  async function run(order: Order, action: OrderAction) {
    setError('')
    try {
      if (action === 'release') {
        const rows = await api.requirements(order.code)
        setPreview({ code: order.code, rows })
        return
      }
      if (action === 'complete') {
        const produced = Number(prompt(`Số lượng đạt (tối đa ${order.quantity})`, String(order.quantity)))
        const scrap = Number(prompt('Số lượng lỗi', '0'))
        if (Number.isNaN(produced) || Number.isNaN(scrap)) return
        await api.complete(order.code, produced, scrap)
      }
      if (action === 'start') await api.start(order.code)
      if (action === 'cancel' && confirm(`Huỷ lệnh ${order.code}?`)) await api.cancel(order.code)
      load()
    } catch (e) {
      setError((e as Error).message)
    }
  }

  async function confirmRelease() {
    if (!preview) return
    try {
      await api.release(preview.code)
      setPreview(null)
      load()
    } catch (e) {
      setError((e as Error).message)
    }
  }

  if (!user) return null
  return (
    <div className="space-y-4">
      <div className="flex flex-wrap items-center justify-between gap-3">
        <h1 className="mb-0">Lệnh sản xuất</h1>
        <select aria-label="Lọc trạng thái" className="input w-48" value={filter} onChange={(e) => setFilter(e.target.value as OrderStatus | '')}>
          <option value="">Tất cả trạng thái</option>
          {(Object.keys(STATUS_LABEL) as OrderStatus[]).map((s) => (
            <option key={s} value={s}>
              {STATUS_LABEL[s]}
            </option>
          ))}
        </select>
      </div>
      {canPlan(user.role) && <CreateOrder products={products} onCreated={load} onError={setError} />}
      <ErrorText message={error} />

      {preview && (
        <section className="card border-amber-300" role="dialog" aria-label="Vật tư cần cấp">
          <h2 className="mb-2 font-medium">Vật tư cần cấp cho {preview.code}</h2>
          <table className="table">
            <thead>
              <tr>
                <th>Vật tư</th>
                <th>Cần</th>
                <th>Tồn</th>
                <th />
              </tr>
            </thead>
            <tbody>
              {preview.rows.map((r) => (
                <tr key={r.materialCode}>
                  <td>{r.materialName}</td>
                  <td>
                    {r.required} {r.unit}
                  </td>
                  <td>{r.inStock}</td>
                  <td className={r.enough ? 'text-teal-700' : 'font-medium text-red-600'}>{r.enough ? 'Đủ' : 'Thiếu'}</td>
                </tr>
              ))}
            </tbody>
          </table>
          <div className="mt-3 flex gap-2">
            <button className="btn-primary" disabled={preview.rows.some((r) => !r.enough)} onClick={confirmRelease}>
              Xác nhận cấp vật tư
            </button>
            <button className="btn" onClick={() => setPreview(null)}>
              Đóng
            </button>
          </div>
        </section>
      )}

      <div className="card overflow-x-auto">
        <table className="table">
          <thead>
            <tr>
              <th>Mã lệnh</th>
              <th>Sản phẩm</th>
              <th>SL</th>
              <th>Đạt / lỗi</th>
              <th>Hạn</th>
              <th>Trạng thái</th>
              <th />
            </tr>
          </thead>
          <tbody>
            {orders.map((o) => (
              <tr key={o.code}>
                <td className="font-mono text-xs">{o.code}</td>
                <td>{o.productName}</td>
                <td>{o.quantity}</td>
                <td>{o.status === 'Completed' ? `${o.producedQuantity} / ${o.scrapQuantity}` : '—'}</td>
                <td className={isOverdue(o.dueDate, o.status) ? 'font-medium text-red-600' : ''}>{o.dueDate}</td>
                <td>
                  <span className={`badge ${BADGE[o.status]}`}>{STATUS_LABEL[o.status]}</span>
                </td>
                <td className="space-x-1 whitespace-nowrap">
                  {availableActions(o.status, user.role).map((a) => (
                    <button key={a} className="btn" onClick={() => run(o, a)}>
                      {ACTION_LABEL[a]}
                    </button>
                  ))}
                </td>
              </tr>
            ))}
          </tbody>
        </table>
        {orders.length === 0 && <p className="py-4 text-sm text-slate-500">Chưa có lệnh sản xuất.</p>}
      </div>
    </div>
  )
}

function CreateOrder({ products, onCreated, onError }: { products: Product[]; onCreated: () => void; onError: (m: string) => void }) {
  const [productId, setProductId] = useState('')
  const [quantity, setQuantity] = useState(10)
  const [dueDate, setDueDate] = useState(() => new Date(Date.now() + 3 * 86400000).toISOString().slice(0, 10))

  async function submit(e: FormEvent) {
    e.preventDefault()
    onError('')
    try {
      await api.createOrder(Number(productId), quantity, dueDate)
      onCreated()
    } catch (err) {
      onError((err as Error).message)
    }
  }

  return (
    <form onSubmit={submit} className="card grid gap-3 md:grid-cols-4">
      <select aria-label="Sản phẩm" className="input" required value={productId} onChange={(e) => setProductId(e.target.value)}>
        <option value="">Chọn sản phẩm…</option>
        {products.map((p) => (
          <option key={p.id} value={p.id}>
            {p.code} · {p.name}
          </option>
        ))}
      </select>
      <input aria-label="Số lượng" className="input" type="number" min={1} value={quantity} onChange={(e) => setQuantity(Number(e.target.value))} />
      <input aria-label="Hạn hoàn thành" className="input" type="date" value={dueDate} onChange={(e) => setDueDate(e.target.value)} />
      <button className="btn-primary">Tạo lệnh</button>
    </form>
  )
}
