import { zodResolver } from '@hookform/resolvers/zod'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Copy, Plus, Trash2 } from 'lucide-react'
import { useDeferredValue, useState } from 'react'
import { useFieldArray, useForm } from 'react-hook-form'
import { Link, useNavigate, useParams } from 'react-router-dom'
import { z } from 'zod'
import { useToast } from '../app/toast'
import { api } from '../lib/api'
import type { BenchmarkCase, BenchmarkSuite, EvaluationType, SuiteVisibility } from '../lib/types'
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

const visibilityOptions: SuiteVisibility[] = ['Private', 'Team', 'Public']
const evaluationTypes: EvaluationType[] = [
  'Keywords',
  'Json',
  'Classification',
  'Code',
  'Format',
  'Instruction',
  'Custom',
]

const caseSchema = z.object({
  id: z.string().optional(),
  name: z.string().min(2),
  description: z.string().max(1200),
  category: z.string().min(2),
  systemPrompt: z.string().max(12_000),
  userPrompt: z.string().min(2).max(20_000),
  expectedKeywords: z.string(),
  forbiddenKeywords: z.string(),
  expectedResponseFormat: z.string().min(2),
  expectedJsonFields: z.string(),
  jsonSchema: z.string(),
  minimumLength: z.number().nullable(),
  maximumLength: z.number().nullable(),
  maxDurationMs: z.number().min(500).max(180_000),
  weight: z.number().min(0.1).max(10),
  evaluationType: z.enum(evaluationTypes),
  expectedClassification: z.string().optional(),
  expectedCodeElements: z.string(),
  sortOrder: z.number().min(0),
  isEnabled: z.boolean(),
})

const suiteSchema = z.object({
  name: z.string().min(2).max(160),
  description: z.string().max(1200),
  category: z.string().min(2).max(80),
  tags: z.string(),
  visibility: z.enum(visibilityOptions),
  cases: z.array(caseSchema),
})

type SuiteFormValues = z.infer<typeof suiteSchema>

const defaultCase = (sortOrder: number) => ({
  name: '',
  description: '',
  category: 'General',
  systemPrompt: 'Answer clearly and concisely.',
  userPrompt: '',
  expectedKeywords: '',
  forbiddenKeywords: '',
  expectedResponseFormat: 'text',
  expectedJsonFields: '',
  jsonSchema: '',
  minimumLength: 20,
  maximumLength: 1200,
  maxDurationMs: 12000,
  weight: 1,
  evaluationType: 'Keywords' as EvaluationType,
  expectedClassification: '',
  expectedCodeElements: '',
  sortOrder,
  isEnabled: true,
})

function toSuiteValues(suite?: BenchmarkSuite): SuiteFormValues {
  return {
    name: suite?.name ?? 'New benchmark suite',
    description: suite?.description ?? '',
    category: suite?.category ?? 'General',
    tags: suite?.tags.join(', ') ?? 'demo',
    visibility: suite?.visibility ?? 'Private',
    cases:
      suite?.cases?.map((benchmarkCase) => ({
        id: benchmarkCase.id,
        name: benchmarkCase.name,
        description: benchmarkCase.description,
        category: benchmarkCase.category,
        systemPrompt: benchmarkCase.systemPrompt,
        userPrompt: benchmarkCase.userPrompt,
        expectedKeywords: benchmarkCase.expectedKeywords.join(', '),
        forbiddenKeywords: benchmarkCase.forbiddenKeywords.join(', '),
        expectedResponseFormat: benchmarkCase.expectedResponseFormat,
        expectedJsonFields: benchmarkCase.expectedJsonFields.join(', '),
        jsonSchema: benchmarkCase.jsonSchema,
        minimumLength: benchmarkCase.minimumLength ?? null,
        maximumLength: benchmarkCase.maximumLength ?? null,
        maxDurationMs: benchmarkCase.maxDurationMs,
        weight: benchmarkCase.weight,
        evaluationType: benchmarkCase.evaluationType,
        expectedClassification: benchmarkCase.expectedClassification ?? '',
        expectedCodeElements: benchmarkCase.expectedCodeElements.join(', '),
        sortOrder: benchmarkCase.sortOrder,
        isEnabled: benchmarkCase.isEnabled,
      })) ?? Array.from({ length: 3 }, (_, index) => defaultCase(index)),
  }
}

function mapCasePayload(caseValue: SuiteFormValues['cases'][number], index: number) {
  return {
    ...caseValue,
    expectedKeywords: splitCsv(caseValue.expectedKeywords),
    forbiddenKeywords: splitCsv(caseValue.forbiddenKeywords),
    expectedJsonFields: splitCsv(caseValue.expectedJsonFields),
    expectedCodeElements: splitCsv(caseValue.expectedCodeElements),
    sortOrder: index,
    expectedClassification: caseValue.expectedClassification?.trim() || undefined,
  }
}

export function BenchmarksPage() {
  const [search, setSearch] = useState('')
  const [importPayload, setImportPayload] = useState('')
  const deferredSearch = useDeferredValue(search)
  const queryClient = useQueryClient()
  const { pushToast } = useToast()
  const suitesQuery = useQuery({
    queryKey: ['benchmark-suites', deferredSearch],
    queryFn: () => api.listSuites(deferredSearch),
  })

  const duplicateMutation = useMutation({
    mutationFn: api.duplicateSuite,
    onSuccess: () => {
      pushToast('Suite duplicated.', 'success')
      void queryClient.invalidateQueries({ queryKey: ['benchmark-suites'] })
    },
  })

  const importMutation = useMutation({
    mutationFn: () => api.importSuite(importPayload),
    onSuccess: async () => {
      pushToast('Suite imported.', 'success')
      setImportPayload('')
      await queryClient.invalidateQueries({ queryKey: ['benchmark-suites'] })
    },
  })

  return (
    <div className="panel-grid">
      <PageHeader
        eyebrow="Suites"
        title="Benchmark collections"
        description="Curate reusable evaluation suites, export them as JSON and evolve them over time."
        actions={
          <Link to="/benchmarks/new">
            <Button>
              <Plus size={16} /> New suite
            </Button>
          </Link>
        }
      />

      <div className="split-columns">
        <Card title="Suite library" subtitle="Search existing collections and duplicate seeded examples.">
          <div className="table-panel">
            <div className="toolbar">
              <InlineField label="Search suites">
                <input
                  value={search}
                  onChange={(event) => setSearch(event.target.value)}
                  placeholder="General Intelligence, Structured Output…"
                />
              </InlineField>
            </div>

            {suitesQuery.isLoading ? <LoadingState label="Loading suites…" /> : null}
            {suitesQuery.isError ? (
              <ErrorState message={suitesQuery.error.message} onRetry={() => void suitesQuery.refetch()} />
            ) : null}

            {suitesQuery.data?.items.length ? (
              <div className="table-wrap">
                <table>
                  <thead>
                    <tr>
                      <th>Name</th>
                      <th>Category</th>
                      <th>Cases</th>
                      <th>Visibility</th>
                      <th>Actions</th>
                    </tr>
                  </thead>
                  <tbody>
                    {suitesQuery.data.items.map((suite) => (
                      <tr key={suite.id}>
                        <td>
                          <strong>{suite.name}</strong>
                          <div>{suite.description}</div>
                        </td>
                        <td>{suite.category}</td>
                        <td>{suite.caseCount}</td>
                        <td>{suite.visibility}</td>
                        <td>
                          <div className="tabs">
                            <Link to={`/benchmarks/${suite.id}`}>
                              <Button tone="ghost">Details</Button>
                            </Link>
                            <Button
                              tone="ghost"
                              onClick={() => duplicateMutation.mutate(suite.id)}
                              disabled={duplicateMutation.isPending}
                            >
                              <Copy size={16} />
                            </Button>
                          </div>
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            ) : (
              <EmptyState
                title="No suites available"
                description="Create a benchmark suite or import one from a JSON export."
              />
            )}
          </div>
        </Card>

        <Card title="Import suite JSON" subtitle="Paste an exported suite payload to clone it into your workspace.">
          <div className="form-panel form-grid">
            <InlineField label="Export payload">
              <textarea
                value={importPayload}
                onChange={(event) => setImportPayload(event.target.value)}
                placeholder='{"name":"Structured Output","cases":[...]}'
              />
            </InlineField>
            <Button onClick={() => importMutation.mutate()} disabled={importMutation.isPending || !importPayload.trim()}>
              {importMutation.isPending ? 'Importing…' : 'Import suite'}
            </Button>
          </div>
        </Card>
      </div>
    </div>
  )
}

export function BenchmarkEditorPage() {
  const { id } = useParams()
  const isEdit = Boolean(id)
  const navigate = useNavigate()
  const queryClient = useQueryClient()
  const { pushToast } = useToast()
  const suiteQuery = useQuery({
    queryKey: ['benchmark-suite', id],
    queryFn: () => api.getSuite(id!),
    enabled: isEdit,
  })

  const form = useForm<SuiteFormValues>({
    resolver: zodResolver(suiteSchema),
    values: toSuiteValues(suiteQuery.data),
  })

  const fieldArray = useFieldArray({
    control: form.control,
    name: 'cases',
  })

  const saveMutation = useMutation({
    mutationFn: async (values: SuiteFormValues) => {
      const basePayload = {
        name: values.name,
        description: values.description,
        category: values.category,
        tags: splitCsv(values.tags),
        visibility: values.visibility,
      }

      const originalCaseIds = suiteQuery.data?.cases?.map((item) => item.id) ?? []
      const touchedCaseIds: string[] = []

      const suite = isEdit && id
        ? await api.updateSuite(id, basePayload)
        : await api.createSuite(basePayload)

      for (const [index, caseValue] of values.cases.entries()) {
        const payload = mapCasePayload(caseValue, index)
        if (caseValue.id) {
          await api.updateCase(caseValue.id, payload)
          touchedCaseIds.push(caseValue.id)
        } else {
          const createdCase = (await api.addCase(suite.id, payload)) as BenchmarkCase
          touchedCaseIds.push(createdCase.id)
        }
      }

      const removedIds = originalCaseIds.filter((caseId) => !touchedCaseIds.includes(caseId))
      await Promise.all(removedIds.map((caseId) => api.deleteCase(caseId)))
      await api.reorderCases(suite.id, touchedCaseIds)
      return suite
    },
    onSuccess: async (suite) => {
      pushToast(isEdit ? 'Suite updated.' : 'Suite created.', 'success')
      await queryClient.invalidateQueries({ queryKey: ['benchmark-suites'] })
      navigate(`/benchmarks/${suite.id}`)
    },
  })

  return (
    <div className="panel-grid">
      <PageHeader
        eyebrow="Suite editor"
        title={isEdit ? 'Edit benchmark suite' : 'Create benchmark suite'}
        description="Define metadata, author reusable cases and keep the evaluation rules explicit."
      />

      {suiteQuery.isError ? (
        <ErrorState message={suiteQuery.error.message} onRetry={() => void suiteQuery.refetch()} />
      ) : null}

      <Card>
        <form className="form-panel form-grid" onSubmit={form.handleSubmit((values) => saveMutation.mutate(values))}>
          <div className="form-grid two">
            <InlineField label="Name" hint={form.formState.errors.name?.message}>
              <input {...form.register('name')} />
            </InlineField>
            <InlineField label="Visibility">
              <select {...form.register('visibility')}>
                {visibilityOptions.map((visibility) => (
                  <option key={visibility} value={visibility}>
                    {visibility}
                  </option>
                ))}
              </select>
            </InlineField>
          </div>

          <div className="form-grid two">
            <InlineField label="Category">
              <input {...form.register('category')} />
            </InlineField>
            <InlineField label="Tags">
              <input {...form.register('tags')} />
            </InlineField>
          </div>

          <InlineField label="Description">
            <textarea {...form.register('description')} />
          </InlineField>

          <div className="page-actions">
            <Button
              tone="ghost"
              type="button"
              onClick={() => fieldArray.append(defaultCase(fieldArray.fields.length))}
            >
              <Plus size={16} /> Add case
            </Button>
          </div>

          <div className="stack">
            {fieldArray.fields.map((field, index) => (
              <Card
                key={field.id}
                title={`Case ${index + 1}`}
                subtitle="Prompt, expectations and score boundaries."
                actions={
                  <Button
                    tone="danger"
                    type="button"
                    onClick={() => fieldArray.remove(index)}
                  >
                    <Trash2 size={16} />
                  </Button>
                }
              >
                <div className="form-panel form-grid">
                  <div className="form-grid two">
                    <InlineField label="Case name">
                      <input {...form.register(`cases.${index}.name`)} />
                    </InlineField>
                    <InlineField label="Category">
                      <input {...form.register(`cases.${index}.category`)} />
                    </InlineField>
                  </div>

                  <InlineField label="Description">
                    <input {...form.register(`cases.${index}.description`)} />
                  </InlineField>

                  <InlineField label="System prompt">
                    <textarea {...form.register(`cases.${index}.systemPrompt`)} />
                  </InlineField>
                  <InlineField label="User prompt">
                    <textarea {...form.register(`cases.${index}.userPrompt`)} />
                  </InlineField>

                  <div className="form-grid two">
                    <InlineField label="Expected keywords">
                      <input {...form.register(`cases.${index}.expectedKeywords`)} />
                    </InlineField>
                    <InlineField label="Forbidden keywords">
                      <input {...form.register(`cases.${index}.forbiddenKeywords`)} />
                    </InlineField>
                  </div>

                  <div className="form-grid two">
                    <InlineField label="Response format">
                      <input {...form.register(`cases.${index}.expectedResponseFormat`)} />
                    </InlineField>
                    <InlineField label="Evaluation type">
                      <select {...form.register(`cases.${index}.evaluationType`)}>
                        {evaluationTypes.map((type) => (
                          <option key={type} value={type}>
                            {type}
                          </option>
                        ))}
                      </select>
                    </InlineField>
                  </div>

                  <div className="form-grid two">
                    <InlineField label="Expected JSON fields">
                      <input {...form.register(`cases.${index}.expectedJsonFields`)} />
                    </InlineField>
                    <InlineField label="Expected code elements">
                      <input {...form.register(`cases.${index}.expectedCodeElements`)} />
                    </InlineField>
                  </div>

                  <div className="form-grid two">
                    <InlineField label="Expected classification">
                      <input {...form.register(`cases.${index}.expectedClassification`)} />
                    </InlineField>
                    <InlineField label="JSON schema">
                      <input {...form.register(`cases.${index}.jsonSchema`)} />
                    </InlineField>
                  </div>

                  <div className="form-grid two">
                    <InlineField label="Minimum length">
                      <input
                        type="number"
                        {...form.register(`cases.${index}.minimumLength`, {
                          valueAsNumber: true,
                        })}
                      />
                    </InlineField>
                    <InlineField label="Maximum length">
                      <input
                        type="number"
                        {...form.register(`cases.${index}.maximumLength`, {
                          valueAsNumber: true,
                        })}
                      />
                    </InlineField>
                  </div>

                  <div className="form-grid two">
                    <InlineField label="Max duration (ms)">
                      <input
                        type="number"
                        {...form.register(`cases.${index}.maxDurationMs`, { valueAsNumber: true })}
                      />
                    </InlineField>
                    <InlineField label="Weight">
                      <input
                        type="number"
                        step="0.1"
                        {...form.register(`cases.${index}.weight`, { valueAsNumber: true })}
                      />
                    </InlineField>
                  </div>

                  <label className="checkbox-row">
                    <input type="checkbox" {...form.register(`cases.${index}.isEnabled`)} />
                    <span>Enabled</span>
                  </label>
                </div>
              </Card>
            ))}
          </div>

          <div className="page-actions">
            <Button type="submit" disabled={saveMutation.isPending}>
              {saveMutation.isPending ? 'Saving suite…' : isEdit ? 'Save suite' : 'Create suite'}
            </Button>
            <Button tone="ghost" type="button" onClick={() => navigate('/benchmarks')}>
              Cancel
            </Button>
          </div>
        </form>
      </Card>
    </div>
  )
}

export function BenchmarkDetailPage() {
  const { id = '' } = useParams()
  const suiteQuery = useQuery({
    queryKey: ['benchmark-suite', id],
    queryFn: () => api.getSuite(id),
  })

  if (suiteQuery.isLoading) {
    return <LoadingState label="Loading suite details…" />
  }

  if (suiteQuery.isError || !suiteQuery.data) {
    return (
      <ErrorState
        message={suiteQuery.error?.message ?? 'Suite not found.'}
        onRetry={() => void suiteQuery.refetch()}
      />
    )
  }

  const suite = suiteQuery.data
  const cases = suite.cases ?? []

  return (
    <div className="panel-grid">
      <PageHeader
        eyebrow="Suite detail"
        title={suite.name}
        description={suite.description}
        actions={
          <>
            <Link to={`/benchmarks/${suite.id}/edit`}>
              <Button tone="ghost">Edit suite</Button>
            </Link>
            <Link to="/runs/new">
              <Button>Start run</Button>
            </Link>
          </>
        }
      />

      <Card title="Suite metadata" subtitle="Visibility, tagging and reusable scope.">
        <div className="details-panel detail-grid">
          <div>
            <p className="metric-label">Category</p>
            <strong>{suite.category}</strong>
          </div>
          <div>
            <p className="metric-label">Visibility</p>
            <StatusBadge tone="info">{suite.visibility}</StatusBadge>
          </div>
          <div>
            <p className="metric-label">Cases</p>
            <strong>{suite.caseCount}</strong>
          </div>
          <div>
            <p className="metric-label">Tags</p>
            <div className="tabs">
              {suite.tags.map((tag) => (
                <StatusBadge key={tag} tone="neutral">
                  {tag}
                </StatusBadge>
              ))}
            </div>
          </div>
        </div>
      </Card>

      <Card title="Test cases" subtitle="The exact prompts and rules that will drive worker execution.">
        {cases.length === 0 ? (
          <EmptyState
            title="No cases yet"
            description="Add benchmark cases in the editor to make the suite runnable."
          />
        ) : (
          <div className="stack">
            {cases.map((benchmarkCase) => (
              <Card
                key={benchmarkCase.id}
                title={benchmarkCase.name}
                subtitle={`${benchmarkCase.category} · ${benchmarkCase.evaluationType}`}
              >
                <div className="details-panel detail-grid">
                  <div>
                    <p className="metric-label">User prompt</p>
                    <div className="response-block">{benchmarkCase.userPrompt}</div>
                  </div>
                  <div>
                    <p className="metric-label">Expected keywords</p>
                    <div className="tabs">
                      {benchmarkCase.expectedKeywords.map((keyword) => (
                        <StatusBadge key={keyword} tone="success">
                          {keyword}
                        </StatusBadge>
                      ))}
                    </div>
                  </div>
                  <div>
                    <p className="metric-label">Forbidden keywords</p>
                    <div className="tabs">
                      {benchmarkCase.forbiddenKeywords.map((keyword) => (
                        <StatusBadge key={keyword} tone="danger">
                          {keyword}
                        </StatusBadge>
                      ))}
                    </div>
                  </div>
                  <SecondaryLink to={`/benchmarks/${suite.id}/edit`}>Edit this suite</SecondaryLink>
                </div>
              </Card>
            ))}
          </div>
        )}
      </Card>
    </div>
  )
}

function splitCsv(raw: string) {
  return raw
    .split(',')
    .map((entry) => entry.trim())
    .filter(Boolean)
}
