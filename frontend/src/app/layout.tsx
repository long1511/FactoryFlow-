import type { Metadata } from 'next'
import { Shell } from '@/components/Shell'
import { SessionProvider } from '@/lib/session'
import './globals.css'

export const metadata: Metadata = {
  title: 'FactoryFlow',
  description: 'Quản lý lệnh sản xuất và kho vật tư',
}

export default function RootLayout({ children }: { children: React.ReactNode }) {
  return (
    <html lang="vi">
      <body>
        <SessionProvider>
          <Shell>{children}</Shell>
        </SessionProvider>
      </body>
    </html>
  )
}
