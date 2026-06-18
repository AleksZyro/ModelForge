import { AlertTriangle, LoaderCircle } from 'lucide-react'
import { Link } from 'react-router-dom'

export function Button(
  props: React.ButtonHTMLAttributes<HTMLButtonElement> & {
    tone?: 'primary' | 'ghost' | 'danger'
  },
) {
  const { tone = 'primary', className = '', ...rest } = props
  return <button className={`button button-${tone} ${className}`.trim()} {...rest} />
}

export function Card({
  title,
  subtitle,
  actions,
  children,
}: {
  title?: string
  subtitle?: string
  actions?: React.ReactNode
  children: React.ReactNode
}) {
  return (
    <section className="card">
      {(title || subtitle || actions) && (
        <header className="card-header">
          <div>
            {title ? <h2>{title}</h2> : null}
            {subtitle ? <p className="card-subtitle">{subtitle}</p> : null}
          </div>
          {actions}
        </header>
      )}
      {children}
    </section>
  )
}

export function StatusBadge({
  children,
  tone,
}: {
  children: React.ReactNode
  tone: 'neutral' | 'success' | 'warning' | 'danger' | 'info'
}) {
  return <span className={`status-badge status-${tone}`}>{children}</span>
}

export function PageHeader({
  eyebrow,
  title,
  description,
  actions,
}: {
  eyebrow?: string
  title: string
  description: string
  actions?: React.ReactNode
}) {
  return (
    <div className="page-header">
      <div>
        {eyebrow ? <p className="eyebrow">{eyebrow}</p> : null}
        <h1>{title}</h1>
        <p className="page-description">{description}</p>
      </div>
      {actions ? <div className="page-actions">{actions}</div> : null}
    </div>
  )
}

export function EmptyState({
  title,
  description,
  action,
}: {
  title: string
  description: string
  action?: React.ReactNode
}) {
  return (
    <div className="state-panel">
      <h3>{title}</h3>
      <p>{description}</p>
      {action}
    </div>
  )
}

export function ErrorState({
  title,
  message,
  onRetry,
}: {
  title?: string
  message: string
  onRetry?: () => void
}) {
  return (
    <div className="state-panel state-error">
      <AlertTriangle size={28} />
      <h3>{title ?? 'Unable to load data'}</h3>
      <p>{message}</p>
      {onRetry ? <Button onClick={onRetry}>Retry</Button> : null}
    </div>
  )
}

export function SkeletonGrid() {
  return (
    <div className="metric-grid">
      {Array.from({ length: 4 }).map((_, index) => (
        <div key={index} className="card skeleton-card">
          <div className="skeleton-line short" />
          <div className="skeleton-line large" />
          <div className="skeleton-line medium" />
        </div>
      ))}
    </div>
  )
}

export function LoadingState({ label = 'Loading…' }: { label?: string }) {
  return (
    <div className="state-panel">
      <LoaderCircle size={28} className="spin" />
      <p>{label}</p>
    </div>
  )
}

export function MetricCard({
  label,
  value,
  hint,
  trend,
}: {
  label: string
  value: string
  hint: string
  trend: string
}) {
  return (
    <Card>
      <div className="metric-card">
        <p className="metric-label">{label}</p>
        <strong>{value}</strong>
        <span>{hint}</span>
        <em>{trend}</em>
      </div>
    </Card>
  )
}

export function InlineField({
  label,
  children,
  hint,
}: {
  label: string
  children: React.ReactNode
  hint?: string
}) {
  return (
    <label className="form-field">
      <span>{label}</span>
      {children}
      {hint ? <small>{hint}</small> : null}
    </label>
  )
}

export function SecondaryLink({ to, children }: { to: string; children: React.ReactNode }) {
  return (
    <Link to={to} className="secondary-link">
      {children}
    </Link>
  )
}
