'use client'

import { useRouter } from 'next/navigation'
import { useState, type FormEvent } from 'react'
import { ErrorText } from '@/components/Shell'
import { useSession } from '@/lib/session'

const DEMO = ['planner@factoryflow.test', 'operator@factoryflow.test', 'admin@factoryflow.test']

export default function LoginPage() {
  const { login } = useSession()
  const router = useRouter()
  const [email, setEmail] = useState(DEMO[0])
  const [password, setPassword] = useState('password123')
  const [error, setError] = useState('')
  const [busy, setBusy] = useState(false)

  async function submit(e: FormEvent) {
    e.preventDefault()
    setBusy(true)
    setError('')
    try {
      await login(email, password)
      router.replace('/')
    } catch (err) {
      setError((err as Error).message)
    } finally {
      setBusy(false)
    }
  }

  return (
    <form onSubmit={submit} className="card space-y-3">
      <h1>FactoryFlow</h1>
      <label className="block text-sm">
        Email
        <input className="input mt-1" type="email" value={email} onChange={(e) => setEmail(e.target.value)} required />
      </label>
      <label className="block text-sm">
        Mật khẩu
        <input className="input mt-1" type="password" value={password} onChange={(e) => setPassword(e.target.value)} required />
      </label>
      <ErrorText message={error} />
      <button className="btn-primary w-full" disabled={busy}>
        {busy ? 'Đang đăng nhập…' : 'Đăng nhập'}
      </button>
      <p className="text-xs text-slate-500">
        Tài khoản demo (mật khẩu password123):{' '}
        {DEMO.map((d) => (
          <button type="button" key={d} className="mr-2 underline" onClick={() => setEmail(d)}>
            {d.split('@')[0]}
          </button>
        ))}
      </p>
    </form>
  )
}
