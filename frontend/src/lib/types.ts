export type Provider =
  | 'Mock'
  | 'Ollama'
  | 'LmStudio'
  | 'OpenAiCompatible'
  | 'CustomHttp'

export type ConnectionHealth = 'Unknown' | 'Healthy' | 'Degraded' | 'Failed'
export type SuiteVisibility = 'Private' | 'Team' | 'Public'
export type EvaluationType =
  | 'Keywords'
  | 'Json'
  | 'Classification'
  | 'Code'
  | 'Format'
  | 'Instruction'
  | 'Custom'

export type RunStatus = 'Queued' | 'Running' | 'Completed' | 'Failed' | 'Cancelled'
export type RankingProfile = 'Balanced' | 'Quality' | 'Speed' | 'Stability' | 'Custom'

export interface UserSettings {
  theme: 'dark' | 'light'
  preferredRankingProfile: string
  enableLocalProviders: boolean
  defaultTemperature: number
  defaultMaxTokens: number
}

export interface AuthUser {
  id: string
  email: string
  displayName: string
  role: string
  isDemo: boolean
  settings: UserSettings
}

export interface AuthSession {
  user: AuthUser
  accessTokenExpiresAt: string
}

export interface PagedResponse<T> {
  items: T[]
  page: number
  pageSize: number
  totalCount: number
}

export interface ModelEndpoint {
  id: string
  displayName: string
  description: string
  provider: Provider
  modelName: string
  baseUrl: string
  tags: string[]
  contextWindow: number
  supportsStreaming: boolean
  supportsJsonMode: boolean
  maxOutputTokens: number
  requestTimeoutSeconds: number
  isEnabled: boolean
  isFavorite: boolean
  inputTokenPricePer1k?: number | null
  outputTokenPricePer1k?: number | null
  lastConnectionTestAt?: string | null
  connectionStatus: ConnectionHealth
  connectionMessage?: string | null
  maskedApiKey?: string | null
  createdAt: string
  updatedAt: string
}

export interface BenchmarkCase {
  id: string
  name: string
  description: string
  category: string
  systemPrompt: string
  userPrompt: string
  expectedKeywords: string[]
  forbiddenKeywords: string[]
  expectedResponseFormat: string
  expectedJsonFields: string[]
  jsonSchema: string
  minimumLength?: number | null
  maximumLength?: number | null
  maxDurationMs: number
  weight: number
  evaluationType: EvaluationType
  expectedClassification?: string | null
  expectedCodeElements: string[]
  sortOrder: number
  isEnabled: boolean
  createdAt: string
  updatedAt: string
}

export interface BenchmarkSuite {
  id: string
  name: string
  description: string
  category: string
  tags: string[]
  visibility: SuiteVisibility
  caseCount: number
  creator: AuthUser
  createdAt: string
  updatedAt: string
  cases?: BenchmarkCase[]
}

export interface DashboardKpi {
  label: string
  value: string
  hint: string
  trend: string
}

export interface DashboardChartPoint {
  label: string
  value: number
  series: string
}

export interface DashboardActivity {
  runId: string
  name: string
  status: RunStatus
  suiteName: string
  timestamp: string
  completedJobs: number
  totalJobs: number
}

export interface Dashboard {
  kpis: DashboardKpi[]
  responseTimeSeries: DashboardChartPoint[]
  qualityByModel: DashboardChartPoint[]
  tokensPerSecond: DashboardChartPoint[]
  errorRate: DashboardChartPoint[]
  modelRanking: DashboardChartPoint[]
  runsPerDay: DashboardChartPoint[]
  recentRuns: DashboardActivity[]
  runningRuns: DashboardActivity[]
}

export interface RunJobCounts {
  total: number
  completed: number
  successful: number
  failed: number
  queued: number
  running: number
  retrying: number
  cancelled: number
}

export interface RunModelSummary {
  runModelId: string
  modelId: string
  displayName: string
  provider: Provider
  modelName: string
  averageOverallScore: number
  averageQualityScore: number
  averageSpeedScore: number
  averageStabilityScore: number
  averageDurationMs: number
  averageTtftMs: number
  averageTokensPerSecond: number
  successRate: number
  errorRate: number
  averageCost: number
  successfulTests: number
  failedTests: number
}

export interface EvaluationDetail {
  ruleName: string
  passed: boolean
  pointsAwarded: number
  pointsDeducted: number
  message: string
  metadataJson: string
}

export interface RunResult {
  resultId: string
  jobId: string
  caseId: string
  caseName: string
  category: string
  modelId: string
  modelDisplayName: string
  responseText: string
  responseFormat: string
  isSuccess: boolean
  httpStatusCode: number
  durationMs: number
  timeToFirstTokenMs: number
  inputTokens: number
  outputTokens: number
  totalTokens: number
  tokensPerSecond: number
  tokensEstimated: boolean
  qualityScore: number
  speedScore: number
  stabilityScore: number
  overallScore: number
  cost?: number | null
  errorMessage?: string | null
  evaluationDetails: EvaluationDetail[]
}

export interface RunSummary {
  id: string
  name: string
  status: RunStatus
  suiteName: string
  totalJobs: number
  completedJobs: number
  failedJobs: number
  successfulJobs: number
  cancellationRequested: boolean
  createdAt: string
  startedAt?: string | null
  completedAt?: string | null
  lastActivityAt: string
  estimatedCost: number
  estimatedDurationSeconds: number
}

export interface RunDetail {
  id: string
  name: string
  status: RunStatus
  cancellationRequested: boolean
  suite: BenchmarkSuite
  jobCounts: RunJobCounts
  temperature: number
  topP: number
  maxTokens: number
  seed?: number | null
  repetitions: number
  requestTimeoutSeconds: number
  useStreaming: boolean
  parallelism: number
  overrideSystemPrompt?: string | null
  stopSequences: string[]
  rankingProfile: RankingProfile
  createdAt: string
  startedAt?: string | null
  completedAt?: string | null
  lastActivityAt: string
  estimatedCost: number
  estimatedDurationSeconds: number
  models: RunModelSummary[]
  results: RunResult[]
}

export interface ComparisonWeights {
  quality: number
  speed: number
  stability: number
}

export interface ComparisonEntry {
  modelId: string
  displayName: string
  provider: Provider
  modelName: string
  rank: number
  overallScore: number
  qualityScore: number
  speedScore: number
  stabilityScore: number
  averageResponseTime: number
  averageTtft: number
  tokensPerSecond: number
  successRate: number
  errorRate: number
  averageCost: number
  successfulTests: number
  failedTests: number
}

export interface CaseComparison {
  caseId: string
  caseName: string
  category: string
  responses: RunResult[]
}

export interface RunComparison {
  runId: string
  profile: string
  weights: ComparisonWeights
  rankings: ComparisonEntry[]
  caseComparisons: CaseComparison[]
}

export interface PlaygroundResponse {
  modelId: string
  modelDisplayName: string
  provider: string
  modelName: string
  responseText: string
  durationMs: number
  timeToFirstTokenMs: number
  outputTokens: number
  tokensEstimated: boolean
  success: boolean
  errorMessage?: string | null
}

export interface ReportExport {
  run: RunDetail
  comparison: RunComparison
  categoryScores: DashboardChartPoint[]
}

export interface SystemStatus {
  apiStatus: string
  databaseStatus: string
  workerStatus: string
  lastWorkerActivityAt?: string | null
  queuedJobs: number
  runningJobs: number
  version: string
}
