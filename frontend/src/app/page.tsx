'use client'

import { useEffect, useState } from 'react'
import { ErrorText } from '@/components/Shell'
import { api } from '@/lib/api'
import type { Dashboard, OrderStatus } from '@/lib/types'
import { STATUS_LABEL } from '@/lib/workflow'

export default function DashboardPage() {
  const [data, setData] = useState<Dashboard | null>(null)
  const [error, setError] = useState('')

  useEffect(() => {
    api.dashboard().then(setData).catch((e) => setError(e.message))
  }, [])

  if (error) return <ErrorText message={error} />
  if (!data) return <p className="text-slate-500">Đang tải…</p>

  const max = Math.max(1, ...data.output7Days.map((d) => d.produced + d.scrap))
  const open = (['Draft', 'Released', 'InProgress'] as OrderStatus[]).reduce((n, s) => n + data.ordersByStatus[s], 0)

  return (
    <div className="space-y-4">
      <h1>Tổng quan nhà máy</h1>
      <div className="grid grid-cols-2 gap-3 md:grid-cols-4">
        <Stat label="Lệnh đang mở" value={open} />
        <Stat label="Lệnh trễ hạn" value={data.overdueOrders} warn={data.overdueOrders > 0} />
        <Stat label="Vật tư dưới mức tối thiểu" value={data.lowStock.length} warn={data.lowStock.length > 0} />
        <Stat label="Tỉ lệ lỗi 7 ngày" value={`${(data.scrapRate * 100).toFixed(1)}%`} />
      </div>
      <div className="grid gap-4 md:grid-cols-2">
        <section className="card">
          <h2 className="mb-3 font-medium">Sản lượng 7 ngày</h2>
          <div className="flex h-40 items-end gap-2">
            {data.output7Days.map((d) => (
              <div key={d.date} className="flex flex-1 flex-col items-center gap-1" title={`${d.produced} đạt, ${d.scrap} lỗi`}>
                <div className="flex w-full flex-col justify-end" style={{ height: '8rem' }}>
                  <div className="w-full rounded-t bg-red-400" style={{ height: `${(d.scrap / max) * 100}%` }} />
                  <div className="w-full bg-teal-600" style={{ height: `${(d.produced / max) * 100}%` }} />
                </div>
                <span className="text-xs text-slate-500">{d.date.slice(5)}</span>
              </div>
            ))}
          </div>
        </section>
        <section className="card">
          <h2 className="mb-3 font-medium">Lệnh theo trạng thái</h2>
          <ul className="space-y-1 text-sm">
            {(Object.keys(STATUS_LABEL) as OrderStatus[]).map((s) => (
              <li key={s} className="flex justify-between">
                <span>{STATUS_LABEL[s]}</span>
                <b>{data.ordersByStatus[s]}</b>
              </li>
            ))}
          </ul>
          {data.lowStock.length > 0 && (
            <>
              <h2 className="mb-2 mt-4 font-medium">Cần nhập thêm</h2>
              <ul className="space-y-1 text-sm">
                {data.lowStock.map((m) => (
                  <li key={m.id} className="flex justify-between text-red-600">
                    <span>{m.name}</span>
                    <span>
                      {m.stock} / tối thiểu {m.minStock} {m.unit}
                    </span>
                  </li>
                ))}
              </ul>
            </>
          )}
        </section>
      </div>
    </div>
  )
}

function Stat({ label, value, warn = false }: { label: string; value: number | string; warn?: boolean }) {
  return (
    <div className="card">
      <p className="text-xs text-slate-500">{label}</p>
      <p className={`mt-1 text-2xl font-semibold ${warn ? 'text-red-600' : 'text-teal-700 dark:text-teal-400'}`}>{value}</p>
    </div>
  )
}
