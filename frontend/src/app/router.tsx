import { createBrowserRouter } from 'react-router-dom'
import { AuthProvider, ProtectedRoute, PublicOnlyRoute } from './auth'
import { ToastProvider } from './toast'
import { AppShell } from '../components/layout'
import { DashboardPage } from '../pages/DashboardPage'
import {
  LoginPage,
  RegisterPage,
} from '../pages/AuthPages'
import {
  BenchmarksPage,
  BenchmarkDetailPage,
  BenchmarkEditorPage,
} from '../pages/BenchmarkPages'
import {
  ModelDetailPage,
  ModelEditorPage,
  ModelsPage,
} from '../pages/ModelPages'
import {
  AboutPage,
  NotFoundPage,
  PlaygroundPage,
  ProfilePage,
  ReportPage,
  SettingsPage,
} from '../pages/OtherPages'
import {
  ComparePage,
  RunDetailPage,
  RunWizardPage,
  RunsPage,
} from '../pages/RunPages'

function Providers({ children }: { children: React.ReactNode }) {
  return (
    <ToastProvider>
      <AuthProvider>{children}</AuthProvider>
    </ToastProvider>
  )
}

export const router = createBrowserRouter([
  {
    element: (
      <Providers>
        <PublicOnlyRoute />
      </Providers>
    ),
    children: [
      { path: '/login', element: <LoginPage /> },
      { path: '/register', element: <RegisterPage /> },
    ],
  },
  {
    element: (
      <Providers>
        <ProtectedRoute />
      </Providers>
    ),
    children: [
      {
        element: <AppShell />,
        children: [
          { path: '/', element: <DashboardPage /> },
          { path: '/dashboard', element: <DashboardPage /> },
          { path: '/models', element: <ModelsPage /> },
          { path: '/models/new', element: <ModelEditorPage /> },
          { path: '/models/:id', element: <ModelDetailPage /> },
          { path: '/models/:id/edit', element: <ModelEditorPage /> },
          { path: '/benchmarks', element: <BenchmarksPage /> },
          { path: '/benchmarks/new', element: <BenchmarkEditorPage /> },
          { path: '/benchmarks/:id', element: <BenchmarkDetailPage /> },
          { path: '/benchmarks/:id/edit', element: <BenchmarkEditorPage /> },
          { path: '/runs', element: <RunsPage /> },
          { path: '/runs/new', element: <RunWizardPage /> },
          { path: '/runs/:id', element: <RunDetailPage /> },
          { path: '/compare/:id', element: <ComparePage /> },
          { path: '/reports/:id', element: <ReportPage /> },
          { path: '/playground', element: <PlaygroundPage /> },
          { path: '/settings', element: <SettingsPage /> },
          { path: '/profile', element: <ProfilePage /> },
          { path: '/about', element: <AboutPage /> },
          { path: '*', element: <NotFoundPage /> },
        ],
      },
    ],
  },
])
