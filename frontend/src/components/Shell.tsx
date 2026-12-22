'use client'

import Link from 'next/link'
import { usePathname, useRouter } from 'next/navigation'
import { useEffect, type ReactNode } from 'react'
import { useSession } from '@/lib/session'

const NAV = [
  { href: '/', label: 'Tổng quan' },
  { href: '/orders', label: 'Lệnh sản xuất' },
  { href: '/materials', label: 'Vật tư' },
  { href: '/products', label: 'Sản phẩm & định mức' },
]

export function Shell({ children }: { children: ReactNode }) {
  const { user, ready, logout } = useSession()
  const pathname = usePathname()
  const router = useRouter()
  const isLogin = pathname === '/login'

  useEffect(() => {
    if (ready && !user && !isLogin) router.replace('/login')
  }, [ready, user, isLogin, router])

  if (isLogin) return <main className="mx-auto max-w-sm px-4 py-16">{children}</main>
  if (!ready || !user) return <p className="p-8 text-slate-500">Đang tải…</p>

  return (
    <div className="min-h-screen">
      <header className="border-b border-slate-200 bg-white dark:border-slate-800 dark:bg-slate-900">
        <div className="mx-auto flex max-w-6xl flex-wrap items-center gap-6 px-4 py-3">
          <span className="font-semibold text-teal-700 dark:text-teal-400">FactoryFlow</span>
          <nav className="flex flex-1 flex-wrap gap-4 text-sm">
            {NAV.map((n) => (
              <Link
                key={n.href}
                href={n.href}
                className={pathname === n.href ? 'font-medium text-teal-700 dark:text-teal-400' : 'text-slate-500 hover:text-slate-900 dark:hover:text-slate-100'}
              >
                {n.label}
              </Link>
            ))}
          </nav>
          <span className="text-sm text-slate-500">
            {user.fullName} · <b>{user.role}</b>
          </span>
          <button onClick={logout} className="btn">
            Đăng xuất
          </button>
        </div>
      </header>
      <main className="mx-auto max-w-6xl px-4 py-6">{children}</main>
    </div>
  )
}

export function ErrorText({ message }: { message: string }) {
  if (!message) return null
  return (
    <p role="alert" className="text-sm text-red-600">
      {message}
    </p>
  )
}
