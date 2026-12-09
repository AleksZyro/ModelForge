import { screen } from '@testing-library/react'
import { vi } from 'vitest'
import { api } from '../lib/api'
import type { ReportExport, RunResult } from '../lib/types'
import { renderWithProviders } from '../test/render'
import { ReportPage } from './OtherPages'

vi.mock('../lib/api', async () => {
  const actual = await vi.importActual<typeof import('../lib/api')>('../lib/api')
  return { ...actual, api: { ...actual.api, getReport: vi.fn() } }
})
vi.mock('react-router-dom', async () => {
  const actual = await vi.importActual<typeof import('react-router-dom')>('react-router-dom')
  return { ...actual, useParams: () => ({ id: 'run-1' }) }
})

function fixture(results: RunResult[] = []): ReportExport {
  return {
    run: { id: 'run-1', name: 'Fixture report', status: 'Completed', models: [], results } as ReportExport['run'],
    comparison: { runId: 'run-1', profile: 'Balanced', weights: { quality: 40, speed: 30, stability: 30 }, rankings: [], caseComparisons: [] },
    categoryScores: [],
  }
}

it('renders each export option as one native link without a nested button', async () => {
  vi.mocked(api.getReport).mockResolvedValue(fixture())
  renderWithProviders(<ReportPage />)

  const json = await screen.findByRole('link', { name: /export json/i })
  expect(json).toHaveAttribute('href', api.getReportJsonUrl('run-1'))
  expect(json).toHaveAttribute('target', '_blank')
  expect(json.querySelector('button')).toBeNull()
  expect(screen.getByRole('link', { name: /export csv/i })).toBeInTheDocument()
  expect(screen.getByRole('link', { name: /export markdown/i })).toBeInTheDocument()
  expect(screen.getByRole('link', { name: /printable report/i })).toBeInTheDocument()
})

it('explains an empty response section and keeps report exports available', async () => {
  vi.mocked(api.getReport).mockResolvedValue(fixture())
  renderWithProviders(<ReportPage />)

  expect(await screen.findByRole('heading', { name: 'No stored responses' })).toBeInTheDocument()
  expect(screen.getByText('This run has no response data available to review.')).toBeInTheDocument()
  const exportLink = screen.getByRole('link', { name: /export csv/i })
  expect(exportLink).toBeEnabled()
  expect(exportLink).toHaveAttribute('href', api.getReportCsvUrl('run-1'))
  expect(screen.queryByText('Outcome')).not.toBeInTheDocument()
})
