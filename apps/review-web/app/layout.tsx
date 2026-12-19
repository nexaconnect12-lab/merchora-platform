import type { Metadata } from 'next';
import './style.css';
export const metadata: Metadata = { title: 'Merchora Review', description: 'Private business review', robots: { index: false, follow: false } };
export default function Layout({ children }: Readonly<{ children: React.ReactNode }>) { return <html lang="en"><body><div className="shell"><header><a className="brand" href="/">merchora<span>REVIEW</span></a><span className="muted">Read-only workspace</span></header>{children}<footer>Merchora · Private business review</footer></div></body></html>; }
