import type { NextConfig } from 'next';
import { resolve } from 'node:path';
const config: NextConfig = {
  turbopack: { root: resolve(import.meta.dirname, '../..') },
  poweredByHeader: false,
  serverExternalPackages: ['openid-client'],
  experimental: { cpus: 2 },
  async headers() {
    return [{ source: '/:path*', headers: [
      { key: 'Cache-Control', value: 'no-store' },
      { key: 'Referrer-Policy', value: 'strict-origin' },
      { key: 'X-Content-Type-Options', value: 'nosniff' },
      { key: 'X-Frame-Options', value: 'DENY' }
    ] }];
  }
};
export default config;
