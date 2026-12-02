import type { CSSProperties } from 'react'
import styles from './reference-components.module.css'

type RequirementStatus = 'Verified' | 'In progress' | 'Completed'

export interface SchoolRequirementCardProps {
  schoolName: string
  title: string
  category: string
  status: RequirementStatus
  imageUrl: string
  imageAlt: string
  imageKind: 'Genuine' | 'Illustrative' | 'AI-generated'
  reviewedOn: string
  href: string
}

export function SchoolRequirementCard(props: SchoolRequirementCardProps) {
  return (
    <article className={styles.card}>
      <div className={styles.media}>
        <img src={props.imageUrl} alt={props.imageAlt} />
        <span className={styles.imageLabel}>{props.imageKind}</span>
      </div>
      <div className={styles.cardBody}>
        <div className={styles.metaRow}>
          <span className={styles.category}>{props.category}</span>
          <span className={styles.status} style={{ '--status-color': '#2E7D32' } as CSSProperties}>
            {props.status}
          </span>
        </div>
        <p className={styles.school}>{props.schoolName}</p>
        <h3>{props.title}</h3>
        <p className={styles.reviewed}>Reviewed {props.reviewedOn}</p>
        <a className={styles.primaryLink} href={props.href}>View verified requirement</a>
      </div>
    </article>
  )
}
