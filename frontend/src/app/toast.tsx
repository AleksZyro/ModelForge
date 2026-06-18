import { createContext, useContext, useMemo, useState } from 'react'

type ToastTone = 'success' | 'error' | 'info'

interface Toast {
  id: number
  title: string
  tone: ToastTone
}

interface ToastContextValue {
  pushToast: (title: string, tone?: ToastTone) => void
}

const ToastContext = createContext<ToastContextValue | null>(null)

export function ToastProvider({ children }: { children: React.ReactNode }) {
  const [toasts, setToasts] = useState<Toast[]>([])

  const value = useMemo<ToastContextValue>(
    () => ({
      pushToast(title, tone = 'info') {
        const toast = { id: Date.now() + Math.random(), title, tone }
        setToasts((current) => [...current, toast])
        window.setTimeout(() => {
          setToasts((current) => current.filter((item) => item.id !== toast.id))
        }, 3200)
      },
    }),
    [],
  )

  return (
    <ToastContext.Provider value={value}>
      {children}
      <div className="toast-stack" aria-live="polite">
        {toasts.map((toast) => (
          <div key={toast.id} className={`toast toast-${toast.tone}`}>
            {toast.title}
          </div>
        ))}
      </div>
    </ToastContext.Provider>
  )
}

export function useToast() {
  const context = useContext(ToastContext)
  if (!context) {
    throw new Error('useToast must be used inside ToastProvider')
  }

  return context
}
