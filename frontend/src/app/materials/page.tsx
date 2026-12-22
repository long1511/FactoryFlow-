'use client'

import { useCallback, useEffect, useState } from 'react'
import { ErrorText } from '@/components/Shell'
import { api } from '@/lib/api'
import { useSession } from '@/lib/session'
import type { Material, Movement } from '@/lib/types'
import { canPlan } from '@/lib/workflow'

const MOVE_LABEL: Record<Movement['type'], string> = { Receipt: 'Nhập', Consumption: 'Cấp SX', Return: 'Trả lại', Adjustment: 'Kiểm kê' }

export default function MaterialsPage() {
  const { user } = useSession()
  const [search, setSearch] = useState('')
  const [lowOnly, setLowOnly] = useState(false)
  const [items, setItems] = useState<Material[]>([])
  const [selected, setSelected] = useState<Material | null>(null)
  const [moves, setMoves] = useState<Movement[]>([])
  const [error, setError] = useState('')

  const load = useCallback(() => {
    api.materials(search, lowOnly).then(setItems).catch((e) => setError(e.message))
  }, [search, lowOnly])
  useEffect(() => {
    const t = setTimeout(load, 250)
    return () => clearTimeout(t)
  }, [load])

  async function open(m: Material) {
    setSelected(m)
    setMoves(await api.movements(m.id))
  }

  async function receive(m: Material) {
    const qty = Number(prompt(`Nhập kho ${m.name} (${m.unit})`, '100'))
    if (!qty || qty < 1) return
    try {
      await api.receive(m.id, qty, 'Nhập từ giao diện')
      load()
      if (selected?.id === m.id) setMoves(await api.movements(m.id))
    } catch (e) {
      setError((e as Error).message)
    }
  }

  if (!user) return null
  return (
    <div className="space-y-4">
      <h1>Kho vật tư</h1>
      <div className="flex flex-wrap items-center gap-3">
        <input className="input max-w-xs" placeholder="Tìm mã hoặc tên…" value={search} onChange={(e) => setSearch(e.target.value)} aria-label="Tìm vật tư" />
        <label className="flex items-center gap-2 text-sm">
          <input type="checkbox" checked={lowOnly} onChange={(e) => setLowOnly(e.target.checked)} /> Chỉ vật tư dưới mức tối thiểu
        </label>
      </div>
      <ErrorText message={error} />
      <div className="grid gap-4 md:grid-cols-[2fr_1fr]">
        <div className="card overflow-x-auto">
          <table className="table">
            <thead>
              <tr>
                <th>Mã</th>
                <th>Tên</th>
                <th>Tồn</th>
                <th>Tối thiểu</th>
                <th />
              </tr>
            </thead>
            <tbody>
              {items.map((m) => (
                <tr key={m.id} className={m.isLow ? 'text-red-600' : ''}>
                  <td className="font-mono text-xs">{m.code}</td>
                  <td>
                    <button className="underline-offset-2 hover:underline" onClick={() => open(m)}>
                      {m.name}
                    </button>
                  </td>
                  <td>
                    {m.stock} {m.unit}
                  </td>
                  <td>{m.minStock}</td>
                  <td>
                    {canPlan(user.role) && (
                      <button className="btn" onClick={() => receive(m)}>
                        Nhập kho
                      </button>
                    )}
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        <aside className="card">
          <h2 className="mb-2 font-medium">{selected ? `Thẻ kho: ${selected.name}` : 'Chọn vật tư để xem thẻ kho'}</h2>
          <ul className="space-y-1 text-sm">
            {moves.map((mv) => (
              <li key={mv.id} className="flex justify-between gap-2">
                <span>
                  {MOVE_LABEL[mv.type]} {mv.reference && <span className="font-mono text-xs text-slate-500">{mv.reference}</span>}
                </span>
                <span className={mv.quantity < 0 ? 'text-red-600' : 'text-teal-700'}>
                  {mv.quantity > 0 ? '+' : ''}
                  {mv.quantity} → {mv.stockAfter}
                </span>
              </li>
            ))}
          </ul>
        </aside>
      </div>
    </div>
  )
}
