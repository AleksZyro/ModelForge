import { zodResolver } from '@hookform/resolvers/zod'
import { useForm } from 'react-hook-form'
import { Link } from 'react-router-dom'
import { z } from 'zod'
import { useAuth } from '../app/auth'
import { Button, Card, InlineField } from '../components/ui'

const loginSchema = z.object({
  email: z.email(),
  password: z.string().min(8),
})

const registerSchema = loginSchema.extend({
  displayName: z.string().min(2).max(200),
  password: z.string().min(12).max(128),
})

type LoginValues = z.infer<typeof loginSchema>
type RegisterValues = z.infer<typeof registerSchema>

export function LoginPage() {
  const { login } = useAuth()
  const {
    register,
    handleSubmit,
    formState: { errors, isSubmitting },
  } = useForm<LoginValues>({
    resolver: zodResolver(loginSchema),
    defaultValues: {
      email: 'demo@modelforge.local',
      password: 'ModelForge123!',
    },
  })

  return (
    <div className="auth-page">
      <Card title="Access ModelForge" subtitle="Sign in to the local demo workspace or your own seeded account.">
        <div className="auth-panel">
          <div className="hero-note">
            <strong>Local demo credentials</strong>
            <p className="mono">demo@modelforge.local / ModelForge123!</p>
          </div>
          <form className="form-grid" onSubmit={handleSubmit((values) => login(values))}>
            <InlineField label="Email" hint={errors.email?.message}>
              <input {...register('email')} placeholder="demo@modelforge.local" />
            </InlineField>
            <InlineField label="Password" hint={errors.password?.message}>
              <input {...register('password')} type="password" placeholder="••••••••••••" />
            </InlineField>
            <Button type="submit" disabled={isSubmitting}>
              {isSubmitting ? 'Signing in…' : 'Sign in'}
            </Button>
          </form>
          <p>
            Need an isolated account? <Link className="secondary-link" to="/register">Create one</Link>.
          </p>
        </div>
      </Card>
    </div>
  )
}

export function RegisterPage() {
  const { register: registerAccount } = useAuth()
  const {
    register,
    handleSubmit,
    formState: { errors, isSubmitting },
  } = useForm<RegisterValues>({
    resolver: zodResolver(registerSchema),
    defaultValues: {
      displayName: 'Portfolio User',
      email: '',
      password: '',
    },
  })

  return (
    <div className="auth-page">
      <Card title="Create a workspace" subtitle="Provision a local account with isolated models, suites and benchmark runs.">
        <div className="auth-panel">
          <form className="form-grid" onSubmit={handleSubmit((values) => registerAccount(values))}>
            <InlineField label="Display name" hint={errors.displayName?.message}>
              <input {...register('displayName')} placeholder="Ada Lovelace" />
            </InlineField>
            <InlineField label="Email" hint={errors.email?.message}>
              <input {...register('email')} placeholder="you@example.com" />
            </InlineField>
            <InlineField label="Password" hint={errors.password?.message}>
              <input
                {...register('password')}
                type="password"
                placeholder="Use at least 12 characters"
              />
            </InlineField>
            <Button type="submit" disabled={isSubmitting}>
              {isSubmitting ? 'Creating account…' : 'Create account'}
            </Button>
          </form>
          <p>
            Already have access? <Link className="secondary-link" to="/login">Sign in</Link>.
          </p>
        </div>
      </Card>
    </div>
  )
}
