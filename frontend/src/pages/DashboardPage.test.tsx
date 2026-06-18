import { screen } from '@testing-library/react'
import { vi } from 'vitest'
import { DashboardPage } from './DashboardPage'
import { api } from '../lib/api'
import { renderWithProviders } from '../test/render'

vi.mock('../lib/api', async () => {
  const actual = await vi.importActual<typeof import('../lib/api')>('../lib/api')
  return {
    ...actual,
    api: {
      ...actual.api,
      getDashboard: vi.fn(),
    },
  }
})

describe('DashboardPage', () => {
  it('renders a loading state before data resolves', () => {
    vi.mocked(api.getDashboard).mockReturnValue(new Promise(() => undefined) as never)
    const { container } = renderWithProviders(<DashboardPage />)

    expect(container.querySelector('.skeleton-card')).toBeInTheDocument()
  })

  it('renders dashboard metrics and chart labels', async () => {
    vi.mocked(api.getDashboard).mockResolvedValue({
      kpis: [{ label: 'Registered models', value: '4', hint: 'All configured providers', trend: '4 active' }],
      responseTimeSeries: [{ label: '06-18', value: 820, series: 'Response time' }],
      qualityByModel: [{ label: 'ModelForge Balanced', value: 84, series: 'Quality' }],
      tokensPerSecond: [{ label: 'ModelForge Balanced', value: 42, series: 'Tokens per second' }],
      errorRate: [{ label: 'ModelForge Experimental', value: 18, series: 'Error rate' }],
      modelRanking: [{ label: 'ModelForge Accurate', value: 91, series: 'Ranking' }],
      runsPerDay: [{ label: '06-18', value: 2, series: 'Runs' }],
      recentRuns: [
        {
          runId: 'run-1',
          name: 'Demo run',
          status: 'Completed',
          suiteName: 'General Intelligence',
          timestamp: '2026-06-18T00:00:00Z',
          completedJobs: 40,
          totalJobs: 40,
        },
      ],
      runningRuns: [],
    })

    renderWithProviders(<DashboardPage />)

    expect(await screen.findByText('Registered models')).toBeInTheDocument()
    expect(screen.getByText('4')).toBeInTheDocument()
    expect(screen.getByText('Demo run')).toBeInTheDocument()
  })
})
