import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { vi } from 'vitest'
import { LoginPage } from './AuthPages'
import { renderWithProviders } from '../test/render'

const loginMock = vi.fn()

vi.mock('../app/auth', () => ({
  useAuth: () => ({
    login: loginMock,
    register: vi.fn(),
  }),
}))

describe('LoginPage', () => {
  it('submits the login form with demo credentials', async () => {
    const user = userEvent.setup()
    renderWithProviders(<LoginPage />)

    await user.click(screen.getByRole('button', { name: /sign in/i }))

    expect(loginMock).toHaveBeenCalledWith({
      email: 'demo@modelforge.local',
      password: 'ModelForge123!',
    })
  })

  it('shows validation when the email is invalid', async () => {
    const user = userEvent.setup()
    renderWithProviders(<LoginPage />)

    const emailField = screen.getByPlaceholderText('demo@modelforge.local')
    await user.clear(emailField)
    await user.type(emailField, 'not-an-email')
    await user.click(screen.getByRole('button', { name: /sign in/i }))

    expect(await screen.findByText(/invalid email/i)).toBeInTheDocument()
  })
})
