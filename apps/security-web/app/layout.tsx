import type { ReactNode } from 'react';
export default function Layout({children}:{children:ReactNode}){return <html lang="en"><body style={{fontFamily:'system-ui',margin:'2rem auto',padding:'0 1rem',maxWidth:850,overflowWrap:'anywhere'}}>{children}</body></html>;}
