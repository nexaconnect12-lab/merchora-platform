import type { Metadata } from 'next';
import './style.css';
export const metadata: Metadata = { title: 'Merchora Seller', description: 'Your private Merchora workspace', robots: { index: false, follow: false } };
export default function Layout({ children }: Readonly<{ children: React.ReactNode }>) {
  return <html lang="en"><body><div className="shell"><header><a className="brand" href="/">merchora<span>SELLER</span></a><span className="header-note">Capture Once. Sell Everywhere.</span></header>{children}<footer>Merchora Seller · Private workspace <span>Development preview</span></footer></div></body></html>;
}
