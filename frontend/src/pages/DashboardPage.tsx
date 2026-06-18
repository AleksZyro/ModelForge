import { useQuery } from '@tanstack/react-query'
import {
  Bar,
  BarChart,
  CartesianGrid,
  Legend,
  Line,
  LineChart,
  ResponsiveContainer,
  Tooltip,
  XAxis,
  YAxis,
} from 'recharts'
import { api } from '../lib/api'
import { Card, EmptyState, ErrorState, MetricCard, PageHeader, SkeletonGrid } from '../components/ui'

export function DashboardPage() {
  const dashboardQuery = useQuery({
    queryKey: ['dashboard'],
    queryFn: api.getDashboard,
  })

  if (dashboardQuery.isLoading) {
    return (
      <div className="panel-grid">
        <PageHeader
          eyebrow="Overview"
          title="Benchmark operations"
          description="Operational telemetry across models, suites and seeded benchmark runs."
        />
        <SkeletonGrid />
      </div>
    )
  }

  if (dashboardQuery.isError) {
    return (
      <ErrorState
        message={dashboardQuery.error.message}
        onRetry={() => void dashboardQuery.refetch()}
      />
    )
  }

  const dashboard = dashboardQuery.data!
  const hasData = dashboard.recentRuns.length > 0

  return (
    <div className="panel-grid">
      <PageHeader
        eyebrow="Overview"
        title="Benchmark operations"
        description="Operational telemetry across models, suites and seeded benchmark runs."
      />

      <div className="metric-grid">
        {dashboard.kpis.map((kpi) => (
          <MetricCard key={kpi.label} {...kpi} />
        ))}
      </div>

      {!hasData ? (
        <EmptyState
          title="No benchmark telemetry yet"
          description="Create a run to populate the dashboard with performance, quality and stability metrics."
        />
      ) : (
        <>
          <div className="split-columns">
            <Card title="Response time trend" subtitle="Average end-to-end completion latency per day.">
              <div className="chart-frame">
                <ResponsiveContainer width="100%" height="100%">
                  <LineChart data={dashboard.responseTimeSeries}>
                    <CartesianGrid stroke="rgba(255,255,255,0.08)" vertical={false} />
                    <XAxis dataKey="label" stroke="#89a0c0" />
                    <YAxis stroke="#89a0c0" />
                    <Tooltip />
                    <Line type="monotone" dataKey="value" stroke="#79f2c0" strokeWidth={3} />
                  </LineChart>
                </ResponsiveContainer>
              </div>
            </Card>

            <Card title="Runs per day" subtitle="Execution cadence over the currently seeded history.">
              <div className="chart-frame">
                <ResponsiveContainer width="100%" height="100%">
                  <BarChart data={dashboard.runsPerDay}>
                    <CartesianGrid stroke="rgba(255,255,255,0.08)" vertical={false} />
                    <XAxis dataKey="label" stroke="#89a0c0" />
                    <YAxis stroke="#89a0c0" />
                    <Tooltip />
                    <Bar dataKey="value" fill="#74b9ff" radius={[8, 8, 0, 0]} />
                  </BarChart>
                </ResponsiveContainer>
              </div>
            </Card>
          </div>

          <div className="split-columns">
            <Card title="Quality by model" subtitle="Rule-based answer quality across all completed cases.">
              <div className="chart-frame">
                <ResponsiveContainer width="100%" height="100%">
                  <BarChart data={dashboard.qualityByModel} layout="vertical">
                    <CartesianGrid stroke="rgba(255,255,255,0.08)" horizontal={false} />
                    <XAxis type="number" stroke="#89a0c0" />
                    <YAxis type="category" dataKey="label" stroke="#89a0c0" width={110} />
                    <Tooltip />
                    <Bar dataKey="value" fill="#79f2c0" radius={[0, 8, 8, 0]} />
                  </BarChart>
                </ResponsiveContainer>
              </div>
            </Card>

            <Card title="Model ranking" subtitle="Current overall leaderboard from completed run results.">
              <div className="chart-frame">
                <ResponsiveContainer width="100%" height="100%">
                  <BarChart data={dashboard.modelRanking}>
                    <CartesianGrid stroke="rgba(255,255,255,0.08)" vertical={false} />
                    <XAxis dataKey="label" stroke="#89a0c0" />
                    <YAxis stroke="#89a0c0" />
                    <Tooltip />
                    <Legend />
                    <Bar dataKey="value" fill="#f6c85f" radius={[8, 8, 0, 0]} />
                  </BarChart>
                </ResponsiveContainer>
              </div>
            </Card>
          </div>

          <div className="split-columns">
            <Card title="Recent benchmark activity" subtitle="Latest completed or active runs.">
              <div className="table-wrap">
                <table>
                  <thead>
                    <tr>
                      <th>Run</th>
                      <th>Suite</th>
                      <th>Status</th>
                      <th>Progress</th>
                    </tr>
                  </thead>
                  <tbody>
                    {dashboard.recentRuns.map((run) => (
                      <tr key={run.runId}>
                        <td>{run.name}</td>
                        <td>{run.suiteName}</td>
                        <td>{run.status}</td>
                        <td>
                          {run.completedJobs}/{run.totalJobs}
                        </td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            </Card>

            <Card title="Live queue" subtitle="Runs that still have queued, running or retrying work.">
              {dashboard.runningRuns.length === 0 ? (
                <EmptyState
                  title="Queue is idle"
                  description="All seeded benchmark jobs are complete. Start a new run to watch live progress."
                />
              ) : (
                <div className="table-wrap">
                  <table>
                    <thead>
                      <tr>
                        <th>Run</th>
                        <th>Status</th>
                        <th>Progress</th>
                      </tr>
                    </thead>
                    <tbody>
                      {dashboard.runningRuns.map((run) => (
                        <tr key={run.runId}>
                          <td>{run.name}</td>
                          <td>{run.status}</td>
                          <td>
                            {run.completedJobs}/{run.totalJobs}
                          </td>
                        </tr>
                      ))}
                    </tbody>
                  </table>
                </div>
              )}
            </Card>
          </div>
        </>
      )}
    </div>
  )
}
