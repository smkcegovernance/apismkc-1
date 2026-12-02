import type { ReactNode } from 'react'
import styles from './reference-components.module.css'

const items = ['Overview', 'School profile', 'New requirement', 'Drafts', 'Submitted', 'Returned', 'Approved', 'Progress', 'Completion evidence']

export function HmWorkspaceShell({ children }: { children: ReactNode }) {
  return (
    <div className={styles.shell}>
      <header className={styles.header}>
        <a href="/hm" className={styles.brand}>
          <img src="/assets/SMKC_NEW_LOGO_PNG.png" alt="SMKC" />
          <span><strong>Happy Schools</strong><small>Headmaster workspace</small></span>
        </a>
        <nav aria-label="Account actions"><button type="button">मराठी</button><button type="button">Sign out</button></nav>
      </header>
      <div className={styles.goldRule} />
      <div className={styles.workspace}>
        <aside className={styles.sidebar} aria-label="Headmaster navigation">
          {items.map((item) => <a key={item} href="#">{item}</a>)}
        </aside>
        <main className={styles.main}>{children}</main>
      </div>
    </div>
  )
}
