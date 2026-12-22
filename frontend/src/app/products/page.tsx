'use client'

import { useEffect, useState } from 'react'
import { ErrorText } from '@/components/Shell'
import { api } from '@/lib/api'
import type { Product } from '@/lib/types'

export default function ProductsPage() {
  const [products, setProducts] = useState<Product[]>([])
  const [error, setError] = useState('')

  useEffect(() => {
    api.products().then(setProducts).catch((e) => setError(e.message))
  }, [])

  return (
    <div className="space-y-4">
      <h1>Sản phẩm & định mức vật tư</h1>
      <ErrorText message={error} />
      <div className="grid gap-4 md:grid-cols-2">
        {products.map((p) => (
          <section key={p.id} className="card">
            <h2 className="font-medium">
              {p.name} <span className="font-mono text-xs text-slate-500">{p.code}</span>
            </h2>
            <table className="table mt-2">
              <tbody>
                {p.bom.map((l) => (
                  <tr key={l.materialId}>
                    <td>{l.materialName}</td>
                    <td className="text-right">
                      {l.quantityPerUnit} {l.unit} / sản phẩm
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </section>
        ))}
      </div>
    </div>
  )
}
