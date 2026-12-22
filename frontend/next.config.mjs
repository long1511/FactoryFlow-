/** @type {import('next').NextConfig} */
const apiUrl = process.env.API_URL ?? 'http://localhost:5080'

const nextConfig = {
  output: 'standalone',
  // Same-origin /api calls: no CORS in the browser, the backend URL stays server-side.
  async rewrites() {
    return [{ source: '/api/:path*', destination: `${apiUrl}/api/:path*` }]
  },
}

export default nextConfig
