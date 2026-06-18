import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { CirclePlay, Copy, Network, Plus, Search } from 'lucide-react'
import { useDeferredValue, useMemo, useState } from 'react'
import { useForm } from 'react-hook-form'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { z } from 'zod'
import { useToast } from '../app/toast'
import { api } from '../lib/api'
import type { ModelEndpoint, Provider } from '../lib/types'
import {
  Button,
  Card,
  EmptyState,
  ErrorState,
  InlineField,
  LoadingState,
  PageHeader,
  SecondaryLink,
  StatusBadge,
} from '../components/ui'

const providerOptions: Provider[] = [
  'Mock',
  'Ollama',
  'LmStudio',
  'OpenAiCompatible',
  'CustomHttp',
]

const modelSchema = z.object({
  displayName: z.string().min(2).max(160),
  description: z.string().max(800),
  provider: z.enum(providerOptions),
  modelName: z.string().min(2).max(160),
  baseUrl: z.string().min(1).max(1000),
  tags: z.string(),
  contextWindow: z.number().min(256).max(1_048_576),
  supportsStreaming: z.boolean(),
  supportsJsonMode: z.boolean(),
  maxOutputTokens: z.number().min(16).max(16_384),
  requestTimeoutSeconds: z.number().min(5).max(300),
  isEnabled: z.boolean(),
  isFavorite: z.boolean(),
  apiKey: z.string().optional(),
  inputTokenPricePer1k: z.number().nullable(),
  outputTokenPricePer1k: z.number().nullable(),
})

type ModelFormValues = z.infer<typeof modelSchema>

function toDefaultValues(model?: ModelEndpoint): ModelFormValues {
  return {
    displayName: model?.displayName ?? 'New provider',
    description: model?.description ?? '',
    provider: model?.provider ?? 'Mock',
    modelName: model?.modelName ?? 'ModelForge Balanced',
    baseUrl: model?.baseUrl ?? 'mock://balanced',
    tags: model?.tags.join(', ') ?? 'demo, internal',
    contextWindow: model?.contextWindow ?? 8192,
    supportsStreaming: model?.supportsStreaming ?? true,
    supportsJsonMode: model?.supportsJsonMode ?? true,
    maxOutputTokens: model?.maxOutputTokens ?? 1024,
    requestTimeoutSeconds: model?.requestTimeoutSeconds ?? 45,
    isEnabled: model?.isEnabled ?? true,
    isFavorite: model?.isFavorite ?? false,
    apiKey: '',
    inputTokenPricePer1k: model?.inputTokenPricePer1k ?? null,
    outputTokenPricePer1k: model?.outputTokenPricePer1k ?? null,
  }
}

function mapPayload(values: ModelFormValues) {
  return {
    ...values,
    tags: values.tags
      .split(',')
      .map((entry) => entry.trim())
      .filter(Boolean),
    apiKey: values.apiKey?.trim() ? values.apiKey.trim() : undefined,
  }
}

export function ModelsPage() {
  const [search, setSearch] = useState('')
  const deferredSearch = useDeferredValue(search)
  const { pushToast } = useToast()
  const queryClient = useQueryClient()
  const modelsQuery = useQuery({
    queryKey: ['models', deferredSearch],
    queryFn: () => api.listModels(deferredSearch),
  })

  const duplicateMutation = useMutation({
    mutationFn: api.duplicateModel,
    onSuccess: () => {
      pushToast('Model duplicated.', 'success')
      void queryClient.invalidateQueries({ queryKey: ['models'] })
    },
  })

  const testMutation = useMutation({
    mutationFn: api.testModel,
    onSuccess: (result: any) => {
      pushToast(result.message ?? 'Connection test completed.', result.success ? 'success' : 'error')
      void queryClient.invalidateQueries({ queryKey: ['models'] })
    },
  })

  const items = modelsQuery.data?.items ?? []

  return (
    <div className="panel-grid">
      <PageHeader
        eyebrow="Providers"
        title="Model endpoints"
        description="Register mock, local or external endpoints and validate them before benchmarks touch the queue."
        actions={
          <Link to="/models/new">
            <Button>
              <Plus size={16} /> New model
            </Button>
          </Link>
        }
      />

      <Card>
        <div className="table-panel">
          <div className="toolbar">
            <InlineField label="Search">
              <div className="checkbox-row">
                <Search size={18} />
                <input
                  value={search}
                  onChange={(event) => setSearch(event.target.value)}
                  placeholder="Search models, providers or tags"
                />
              </div>
            </InlineField>
          </div>

          {modelsQuery.isLoading ? <LoadingState label="Loading models…" /> : null}
          {modelsQuery.isError ? (
            <ErrorState message={modelsQuery.error.message} onRetry={() => void modelsQuery.refetch()} />
          ) : null}

          {!modelsQuery.isLoading && !modelsQuery.isError && items.length === 0 ? (
            <EmptyState
              title="No models registered"
              description="Seeded demo models appear here after first launch. You can also add custom OpenAI-compatible endpoints."
            />
          ) : null}

          {items.length > 0 ? (
            <div className="table-wrap">
              <table>
                <thead>
                  <tr>
                    <th>Name</th>
                    <th>Provider</th>
                    <th>Status</th>
                    <th>Context</th>
                    <th>Capabilities</th>
                    <th>Actions</th>
                  </tr>
                </thead>
                <tbody>
                  {items.map((model) => (
                    <tr key={model.id}>
                      <td>
                        <strong>{model.displayName}</strong>
                        <div className="mono">{model.modelName}</div>
                        <small>{model.baseUrl}</small>
                      </td>
                      <td>{model.provider}</td>
                      <td>
                        <StatusBadge tone={statusTone(model.connectionStatus)}>
                          {model.connectionStatus}
                        </StatusBadge>
                      </td>
                      <td>{model.contextWindow.toLocaleString()} tokens</td>
                      <td>
                        {model.supportsStreaming ? 'Streaming' : 'Sync'} /{' '}
                        {model.supportsJsonMode ? 'JSON mode' : 'Text mode'}
                      </td>
                      <td>
                        <div className="tabs">
                          <Link to={`/models/${model.id}`}>
                            <Button tone="ghost">Details</Button>
                          </Link>
                          <Button
                            tone="ghost"
                            onClick={() => duplicateMutation.mutate(model.id)}
                            disabled={duplicateMutation.isPending}
                          >
                            <Copy size={16} />
                          </Button>
                          <Button
                            tone="ghost"
                            onClick={() => testMutation.mutate(model.id)}
                            disabled={testMutation.isPending}
                          >
                            <Network size={16} />
                          </Button>
                        </div>
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          ) : null}
        </div>
      </Card>
    </div>
  )
}

export function ModelEditorPage() {
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const { pushToast } = useToast()
  const { id } = useParams()
  const isEdit = Boolean(id)

  const modelQuery = useQuery({
    queryKey: ['model', id],
    queryFn: () => api.getModel(id!),
    enabled: isEdit,
  })

  const form = useForm<ModelFormValues>({
    resolver: zodResolver(modelSchema),
    values: toDefaultValues(modelQuery.data),
  })

  const mutation = useMutation({
    mutationFn: async (values: ModelFormValues) =>
      isEdit && id
        ? api.updateModel(id, mapPayload(values))
        : api.createModel(mapPayload(values)),
    onSuccess: async (model) => {
      pushToast(isEdit ? 'Model updated.' : 'Model created.', 'success')
      await queryClient.invalidateQueries({ queryKey: ['models'] })
      navigate(`/models/${model.id}`)
    },
  })

  return (
    <div className="panel-grid">
      <PageHeader
        eyebrow="Models"
        title={isEdit ? 'Edit model endpoint' : 'Create model endpoint'}
        description="Define provider behaviour, request limits, pricing hints and the encrypted API key."
      />

      {modelQuery.isError ? (
        <ErrorState message={modelQuery.error.message} onRetry={() => void modelQuery.refetch()} />
      ) : null}

      <Card>
        <form className="form-panel form-grid" onSubmit={form.handleSubmit((values) => mutation.mutate(values))}>
          <div className="form-grid two">
            <InlineField label="Display name" hint={form.formState.errors.displayName?.message}>
              <input {...form.register('displayName')} />
            </InlineField>
            <InlineField label="Provider">
              <select {...form.register('provider')}>
                {providerOptions.map((provider) => (
                  <option key={provider} value={provider}>
                    {provider}
                  </option>
                ))}
              </select>
            </InlineField>
          </div>

          <div className="form-grid two">
            <InlineField label="Model name" hint={form.formState.errors.modelName?.message}>
              <input {...form.register('modelName')} />
            </InlineField>
            <InlineField label="Base URL" hint={form.formState.errors.baseUrl?.message}>
              <input {...form.register('baseUrl')} />
            </InlineField>
          </div>

          <InlineField label="Description">
            <textarea {...form.register('description')} />
          </InlineField>

          <InlineField label="Tags" hint="Comma-separated tags for filtering and portfolio presentation.">
            <input {...form.register('tags')} />
          </InlineField>

          <div className="form-grid two">
            <InlineField label="Context window">
              <input type="number" {...form.register('contextWindow', { valueAsNumber: true })} />
            </InlineField>
            <InlineField label="Max output tokens">
              <input type="number" {...form.register('maxOutputTokens', { valueAsNumber: true })} />
            </InlineField>
          </div>

          <div className="form-grid two">
            <InlineField label="Request timeout (s)">
              <input type="number" {...form.register('requestTimeoutSeconds', { valueAsNumber: true })} />
            </InlineField>
            <InlineField label="API key" hint={modelQuery.data?.maskedApiKey ? `Stored as ${modelQuery.data.maskedApiKey}` : 'Optional for mock providers.'}>
              <input type="password" {...form.register('apiKey')} placeholder="Leave empty to keep the stored key" />
            </InlineField>
          </div>

          <div className="form-grid two">
            <InlineField label="Input token price / 1k">
              <input
                type="number"
                step="0.0001"
                {...form.register('inputTokenPricePer1k', { valueAsNumber: true })}
              />
            </InlineField>
            <InlineField label="Output token price / 1k">
              <input
                type="number"
                step="0.0001"
                {...form.register('outputTokenPricePer1k', { valueAsNumber: true })}
              />
            </InlineField>
          </div>

          <div className="checklist">
            <label className="checkbox-row">
              <input type="checkbox" {...form.register('supportsStreaming')} />
              <span>Supports streaming responses</span>
            </label>
            <label className="checkbox-row">
              <input type="checkbox" {...form.register('supportsJsonMode')} />
              <span>Supports structured JSON output</span>
            </label>
            <label className="checkbox-row">
              <input type="checkbox" {...form.register('isEnabled')} />
              <span>Enabled for new runs</span>
            </label>
            <label className="checkbox-row">
              <input type="checkbox" {...form.register('isFavorite')} />
              <span>Mark as favourite</span>
            </label>
          </div>

          <div className="page-actions">
            <Button type="submit" disabled={mutation.isPending}>
              {mutation.isPending ? 'Saving…' : isEdit ? 'Save changes' : 'Create model'}
            </Button>
            <Button tone="ghost" type="button" onClick={() => navigate('/models')}>
              Cancel
            </Button>
          </div>
        </form>
      </Card>
    </div>
  )
}

export function ModelDetailPage() {
  const { id = '' } = useParams()
  const { pushToast } = useToast()
  const modelQuery = useQuery({
    queryKey: ['model', id],
    queryFn: () => api.getModel(id),
  })
  const availableModelsQuery = useQuery({
    queryKey: ['available-models', id],
    queryFn: () => api.getAvailableModels(id),
  })

  const testMutation = useMutation({
    mutationFn: () => api.testModel(id),
    onSuccess: (result: any) => {
      pushToast(result.message ?? 'Connection test completed.', result.success ? 'success' : 'error')
      void modelQuery.refetch()
    },
  })

  const model = modelQuery.data

  if (modelQuery.isLoading) {
    return <LoadingState label="Loading model details…" />
  }

  if (modelQuery.isError || !model) {
    return (
      <ErrorState
        message={modelQuery.error?.message ?? 'Model not found.'}
        onRetry={() => void modelQuery.refetch()}
      />
    )
  }

  const facts = useMemo(
    () => [
      ['Provider', model.provider],
      ['Endpoint', model.baseUrl],
      ['Context window', `${model.contextWindow.toLocaleString()} tokens`],
      ['Request timeout', `${model.requestTimeoutSeconds}s`],
      ['Capabilities', `${model.supportsStreaming ? 'Streaming' : 'Sync'} / ${model.supportsJsonMode ? 'JSON' : 'Text'}`],
      ['Stored API key', model.maskedApiKey ?? 'Not configured'],
    ],
    [model],
  )

  return (
    <div className="panel-grid">
      <PageHeader
        eyebrow="Model detail"
        title={model.displayName}
        description={model.description || 'No description provided.'}
        actions={
          <>
            <Link to={`/models/${model.id}/edit`}>
              <Button tone="ghost">Edit endpoint</Button>
            </Link>
            <Button onClick={() => testMutation.mutate()} disabled={testMutation.isPending}>
              <CirclePlay size={16} /> Test connection
            </Button>
          </>
        }
      />

      <div className="split-columns">
        <Card title="Configuration" subtitle="Provider settings, encrypted secret state and runtime limits.">
          <div className="details-panel detail-grid">
            {facts.map(([label, value]) => (
              <div key={label}>
                <p className="metric-label">{label}</p>
                <strong>{value}</strong>
              </div>
            ))}
            <div>
              <p className="metric-label">Status</p>
              <StatusBadge tone={statusTone(model.connectionStatus)}>
                {model.connectionStatus}
              </StatusBadge>
            </div>
          </div>
        </Card>

        <Card title="Discovered model IDs" subtitle="Queried from the provider using the current endpoint and credentials.">
          <div className="details-panel">
            {availableModelsQuery.isLoading ? <LoadingState label="Checking available models…" /> : null}
            {availableModelsQuery.isError ? (
              <ErrorState
                message={availableModelsQuery.error.message}
                onRetry={() => void availableModelsQuery.refetch()}
              />
            ) : null}
            {availableModelsQuery.data?.length ? (
              <ul className="stack">
                {availableModelsQuery.data.map((name) => (
                  <li key={name} className="mono">
                    {name}
                  </li>
                ))}
              </ul>
            ) : (
              <EmptyState
                title="No remote list available"
                description="Mock providers return their internal catalogue. External endpoints may only expose the configured model name."
              />
            )}
          </div>
        </Card>
      </div>

      <Card title="Tags and routing hints" subtitle="Useful labels for selection flows, dashboards and report exports.">
        <div className="details-panel">
          <div className="tabs">
            {model.tags.map((tag) => (
              <StatusBadge key={tag} tone="info">
                {tag}
              </StatusBadge>
            ))}
          </div>
          <p>{model.connectionMessage}</p>
          <SecondaryLink to="/playground">Use this model in the playground</SecondaryLink>
        </div>
      </Card>
    </div>
  )
}

function statusTone(status: string): 'neutral' | 'success' | 'warning' | 'danger' | 'info' {
  if (status === 'Healthy') {
    return 'success'
  }
  if (status === 'Degraded') {
    return 'warning'
  }
  if (status === 'Failed') {
    return 'danger'
  }
  return 'neutral'
}
