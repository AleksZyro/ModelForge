import { screen } from '@testing-library/react'
import userEvent from '@testing-library/user-event'
import { vi } from 'vitest'
import { ModelEditorPage, ModelsPage } from './ModelPages'
import { api } from '../lib/api'
import { renderWithProviders } from '../test/render'

vi.mock('../lib/api', async () => {
  const actual = await vi.importActual<typeof import('../lib/api')>('../lib/api')
  return {
    ...actual,
    api: {
      ...actual.api,
      listModels: vi.fn(),
      createModel: vi.fn(),
      updateModel: vi.fn(),
      testModel: vi.fn(),
      duplicateModel: vi.fn(),
    },
  }
})

vi.mock('react-router-dom', async () => {
  const actual = await vi.importActual<typeof import('react-router-dom')>('react-router-dom')
  return {
    ...actual,
    useNavigate: () => vi.fn(),
    useParams: () => ({}),
  }
})

describe('Model pages', () => {
  it('shows an empty state when no models are returned', async () => {
    vi.mocked(api.listModels).mockResolvedValue({
      items: [],
      page: 1,
      pageSize: 20,
      totalCount: 0,
    })
    renderWithProviders(<ModelsPage />)

    expect(await screen.findByText(/no models registered/i)).toBeInTheDocument()
  })

  it('shows validation feedback for invalid model input', async () => {
    const user = userEvent.setup()
    renderWithProviders(<ModelEditorPage />)

    const nameField = screen.getByDisplayValue('New provider')
    await user.clear(nameField)
    await user.click(screen.getByRole('button', { name: /create model/i }))

    expect(await screen.findByText(/too small/i)).toBeInTheDocument()
  })
})
