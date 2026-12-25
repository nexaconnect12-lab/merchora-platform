import type { Metadata } from 'next';
import './style.css';
export const metadata: Metadata = { title: 'Merchora Admin', description: 'Private verification review workspace', robots: { index: false, follow: false } };
export default function Layout({ children }: Readonly<{ children: React.ReactNode }>) {
  return <html lang="en"><body><div className="shell"><header><a className="brand" href="/">merchora<span>ADMIN</span></a><span className="muted">Verification review</span></header>{children}<footer>Merchora · Private review workspace</footer></div></body></html>;
}
