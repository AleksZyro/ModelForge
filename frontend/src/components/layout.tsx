import {
  Activity,
  BarChart3,
  Bolt,
  Boxes,
  CircleUserRound,
  FileText,
  Menu,
  Settings,
  Shapes,
} from 'lucide-react'
import { NavLink, Outlet } from 'react-router-dom'
import { useState } from 'react'
import { useAuth } from '../app/auth'
import { Button } from './ui'

const navItems = [
  { to: '/dashboard', label: 'Dashboard', icon: BarChart3 },
  { to: '/models', label: 'Models', icon: Shapes },
  { to: '/benchmarks', label: 'Benchmarks', icon: Boxes },
  { to: '/runs', label: 'Runs', icon: Activity },
  { to: '/playground', label: 'Playground', icon: Bolt },
  { to: '/settings', label: 'Settings', icon: Settings },
  { to: '/profile', label: 'Profile', icon: CircleUserRound },
  { to: '/about', label: 'About', icon: FileText },
]

export function AppShell() {
  const [sidebarOpen, setSidebarOpen] = useState(false)
  const { user, logout } = useAuth()

  return (
    <div className="app-shell">
      <aside className={`sidebar ${sidebarOpen ? 'sidebar-open' : ''}`}>
        <div className="sidebar-brand">
          <div className="brand-mark">MF</div>
          <div>
            <strong>ModelForge</strong>
            <p>Benchmark control plane</p>
          </div>
        </div>
        <nav className="sidebar-nav">
          {navItems.map((item) => {
            const Icon = item.icon
            return (
              <NavLink
                key={item.to}
                to={item.to}
                className={({ isActive }) =>
                  `nav-item ${isActive ? 'nav-item-active' : ''}`.trim()
                }
                onClick={() => setSidebarOpen(false)}
              >
                <Icon size={18} />
                <span>{item.label}</span>
              </NavLink>
            )
          })}
        </nav>
        <div className="sidebar-footer">
          <p>{user?.displayName}</p>
          <small>{user?.email}</small>
          <Button tone="ghost" onClick={() => void logout()}>
            Sign out
          </Button>
        </div>
      </aside>

      <div className="shell-main">
        <header className="topbar">
          <Button tone="ghost" className="menu-button" onClick={() => setSidebarOpen((value) => !value)}>
            <Menu size={18} />
          </Button>
          <div>
            <p className="eyebrow">Local demo credentials</p>
            <strong>demo@modelforge.local / ModelForge123!</strong>
          </div>
        </header>
        <main className="page-container">
          <Outlet />
        </main>
      </div>
    </div>
  )
}
