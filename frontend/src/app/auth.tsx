import {
  createContext,
  startTransition,
  useContext,
  useEffect,
  useMemo,
  useState,
} from 'react'
import { Navigate, Outlet, useLocation, useNavigate } from 'react-router-dom'
import { api } from '../lib/api'
import type { AuthUser } from '../lib/types'
import { useToast } from './toast'

interface AuthContextValue {
  user: AuthUser | null
  loading: boolean
  refreshUser: () => Promise<void>
  login: (payload: { email: string; password: string }) => Promise<void>
  register: (payload: {
    email: string
    password: string
    displayName: string
  }) => Promise<void>
  logout: () => Promise<void>
}

const AuthContext = createContext<AuthContextValue | null>(null)

export function AuthProvider({ children }: { children: React.ReactNode }) {
  const [user, setUser] = useState<AuthUser | null>(null)
  const [loading, setLoading] = useState(true)
  const navigate = useNavigate()
  const { pushToast } = useToast()

  const refreshUser = async () => {
    try {
      const currentUser = await api.getCurrentUser()
      startTransition(() => setUser(currentUser))
    } catch {
      startTransition(() => setUser(null))
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => {
    void refreshUser()
  }, [])

  const value = useMemo<AuthContextValue>(
    () => ({
      user,
      loading,
      refreshUser,
      async login(payload) {
        const session = await api.login(payload)
        setUser(session.user)
        pushToast('Signed in.', 'success')
        navigate('/dashboard')
      },
      async register(payload) {
        const session = await api.register(payload)
        setUser(session.user)
        pushToast('Account created.', 'success')
        navigate('/dashboard')
      },
      async logout() {
        await api.logout()
        setUser(null)
        pushToast('Signed out.', 'info')
        navigate('/login')
      },
    }),
    [loading, navigate, pushToast, user],
  )

  return <AuthContext.Provider value={value}>{children}</AuthContext.Provider>
}

export function useAuth() {
  const context = useContext(AuthContext)
  if (!context) {
    throw new Error('useAuth must be used inside AuthProvider')
  }
  return context
}

export function ProtectedRoute() {
  const { user, loading } = useAuth()
  const location = useLocation()

  if (loading) {
    return <div className="fullscreen-panel">Loading session…</div>
  }

  if (!user) {
    return <Navigate to="/login" state={{ from: location.pathname }} replace />
  }

  return <Outlet />
}

export function PublicOnlyRoute() {
  const { user, loading } = useAuth()

  if (loading) {
    return <div className="fullscreen-panel">Loading session…</div>
  }

  if (user) {
    return <Navigate to="/dashboard" replace />
  }

  return <Outlet />
}
