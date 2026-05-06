import { useRef, useCallback, useState, useEffect } from 'react'
import './App.css'
import { useFileUpload } from './useFileUpload'
import { useAnalysisMemo } from './useAnalysisMemo'
import { useDismissed } from './useDismissed'
import { usePrevGhosts } from './usePrevGhosts'
import type { MerchantSummary } from './types'

// ── Dev mode ──────────────────────────────────────────────────────────────────
const DEV_MODE = new URLSearchParams(location.search).get('dev') === '1'

const DEV_RESULT = {
  merchants: [
    {
      merchant: 'Netflix',
      occurrences: 6,
      totalAmount: 809.4,
      averageAmount: 134.9,
      minAmount: 134.9,
      maxAmount: 134.9,
      cadenceDays: 30,
      firstChargeDate: new Date(Date.now() - 150 * 864e5).toISOString(),
      lastChargeDate: new Date(Date.now() - 20 * 864e5).toISOString(),
      classification: 'ghost' as const,
      transactions: [],
    },
    {
      merchant: 'City Utilities',
      occurrences: 3,
      totalAmount: 2340,
      averageAmount: 780,
      minAmount: 710,
      maxAmount: 850,
      cadenceDays: 30,
      firstChargeDate: new Date(Date.now() - 90 * 864e5).toISOString(),
      lastChargeDate: new Date(Date.now() - 30 * 864e5).toISOString(),
      classification: 'regular' as const,
      transactions: [],
    },
  ],
  totalTransactionsAnalyzed: 120,
  totalRecurringCharges: 2,
  totalGhostSpend: 809.4,
  totalRegularSpend: 2340,
  recentTransactions: [],
}

// ── Formatters ─────────────────────────────────────────────────────────────────
const sekFmt = new Intl.NumberFormat('sv-SE', { style: 'currency', currency: 'SEK' })
const fmt = (n: number) => sekFmt.format(n)

function fmtDate(iso: string) {
  const d = new Date(iso)
  return d.toLocaleDateString('en-SE', { month: 'short', day: 'numeric' })
}

function fmtSize(bytes: number) {
  if (bytes < 1024) return `${bytes} B`
  if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1)} KB`
  return `${(bytes / (1024 * 1024)).toFixed(1)} MB`
}

// ── GhostIcon ──────────────────────────────────────────────────────────────────
function GhostIcon({ size = 20 }: { size?: number }) {
  return (
    <svg
      width={size}
      height={size}
      viewBox="0 0 24 24"
      fill="currentColor"
      aria-hidden="true"
    >
      {/* Domed head + body */}
      <path d="M12 2C7.03 2 3 6.03 3 11v9l2.5-2.5L8 20l2.5-2.5L13 20l2.5-2.5L18 20l2.5-2.5L23 20v-9C23 6.03 18.97 2 12 2z" />
      {/* White left eye */}
      <ellipse cx="9" cy="11" rx="1.5" ry="2" fill="white" />
      {/* White right eye */}
      <ellipse cx="15" cy="11" rx="1.5" ry="2" fill="white" />
    </svg>
  )
}

// ── Upload zone ────────────────────────────────────────────────────────────────
interface DropZoneProps {
  onFile: (f: File) => void
  uploading: boolean
}

const ACCEPTED = ['.csv', '.xlsx', '.json', '.pdf']

function DropZone({ onFile, uploading }: DropZoneProps) {
  const inputRef = useRef<HTMLInputElement>(null)
  const [dragging, setDragging] = useState(false)

  const handleDrop = useCallback(
    (e: React.DragEvent) => {
      e.preventDefault()
      setDragging(false)
      const file = e.dataTransfer.files[0]
      if (file) onFile(file)
    },
    [onFile],
  )

  const handleChange = useCallback(
    (e: React.ChangeEvent<HTMLInputElement>) => {
      const file = e.target.files?.[0]
      if (file) onFile(file)
    },
    [onFile],
  )

  return (
    <div
      className={`dropzone${dragging ? ' dropzone--over' : ''}${uploading ? ' dropzone--loading' : ''}`}
      onDragOver={e => { e.preventDefault(); setDragging(true) }}
      onDragLeave={() => setDragging(false)}
      onDrop={handleDrop}
      onClick={() => !uploading && inputRef.current?.click()}
      role="button"
      tabIndex={0}
      onKeyDown={e => e.key === 'Enter' && inputRef.current?.click()}
      aria-label="Upload bank file"
    >
      <input
        ref={inputRef}
        type="file"
        accept={ACCEPTED.join(',')}
        className="dropzone__input"
        onChange={handleChange}
        tabIndex={-1}
      />
      <GhostIcon size={28} />
      <p className="dropzone__primary">
        {uploading ? 'Analysing…' : 'Drop your bank file here'}
      </p>
      <p className="dropzone__secondary">
        {uploading ? 'Please wait' : 'or click to browse'}
      </p>
      <div className="format-chips">
        {['CSV', 'XLSX', 'JSON', 'PDF'].map(f => (
          <span key={f} className="format-chip">{f}</span>
        ))}
      </div>
    </div>
  )
}

// ── Merchant row ───────────────────────────────────────────────────────────────
interface MerchantRowProps {
  m: MerchantSummary & {
    rank: number
    annualCost: number
    monthsRunning: number
    isNewGhost: boolean
    isNewThisUpload: boolean
  }
  dismissed: Set<string>
  onDismiss?: (name: string) => void
  onUndismiss?: (name: string) => void
  showDismissed?: boolean
}

function MerchantRow({ m, dismissed, onDismiss, onUndismiss, showDismissed }: MerchantRowProps) {
  const isDismissed = dismissed.has(m.merchant)
  if (isDismissed && !showDismissed) return null

  const isGhost = m.classification === 'ghost'

  return (
    <div className={`merchant-row merchant-row--${m.classification}${isDismissed ? ' merchant-row--dismissed' : ''}`}>
      <div className="merchant-row__left">
        <div className="merchant-row__badges">
          <span className={`badge badge--${m.classification}`}>
            {isGhost ? <><GhostIcon size={12} /> Ghost</> : 'Regular'}
          </span>
          {m.isNewThisUpload && (
            <span className="badge badge--new-scan">New this scan</span>
          )}
          {m.isNewGhost && !m.isNewThisUpload && (
            <span className="badge badge--trial">New · may be a trial</span>
          )}
        </div>
        <div className="merchant-row__name">{m.merchant}</div>
        <div className="merchant-row__meta">
          Every ~{Math.round(m.cadenceDays)} days · {m.occurrences} charges · ~{m.monthsRunning} months
        </div>
      </div>
      <div className="merchant-row__right">
        <div className="merchant-row__spend">
          <span className="merchant-row__total">{fmt(m.totalAmount)}</span>
          <span className="merchant-row__per-charge">{fmt(m.averageAmount)} per charge</span>
        </div>
        {isGhost && (
          <div className="merchant-row__annual">~{fmt(m.annualCost)}/yr</div>
        )}
        {isGhost && !isDismissed && onDismiss && (
          <button
            className="btn-dismiss"
            onClick={() => onDismiss(m.merchant)}
            aria-label={`Dismiss ${m.merchant}`}
          >
            I know about this
          </button>
        )}
        {isDismissed && onUndismiss && (
          <button
            className="btn-undo"
            onClick={() => onUndismiss(m.merchant)}
            aria-label={`Undo dismiss ${m.merchant}`}
          >
            Undo
          </button>
        )}
      </div>
    </div>
  )
}

// ── Export CSV ─────────────────────────────────────────────────────────────────
function exportGhostsCsv(
  ghosts: Array<MerchantSummary & { annualCost: number }>,
  dismissed: Set<string>,
) {
  const active = ghosts.filter(g => !dismissed.has(g.merchant))
  const header = 'Merchant,Per charge (SEK),Times charged,Already paid (SEK),Est. annual (SEK)'
  const rows = active.map(g =>
    [g.merchant, g.averageAmount, g.occurrences, g.totalAmount, g.annualCost].join(','),
  )
  const csv = [header, ...rows].join('\n')
  const blob = new Blob([csv], { type: 'text/csv' })
  const url = URL.createObjectURL(blob)
  const a = document.createElement('a')
  a.href = url
  a.download = 'ghostbill-ghosts.csv'
  a.click()
  URL.revokeObjectURL(url)
}

// ── Main App ───────────────────────────────────────────────────────────────────
export default function App() {
  const { fileState, analysisState, upload, resetFile, resetAll } = useFileUpload()
  const { dismissed, dismiss, undismiss } = useDismissed()
  const { prevGhostNames, saveCurrent } = usePrevGhosts()

  const result = DEV_MODE ? DEV_RESULT : analysisState.result
  const { ghosts, regulars, annualGhostCost } = useAnalysisMemo(result, prevGhostNames)

  // Save current ghosts after analysis
  useEffect(() => {
    if (result && ghosts.length > 0) {
      saveCurrent(ghosts.map(g => g.merchant))
    }
  }, [result, ghosts, saveCurrent])

  const [dismissedError, setDismissedError] = useState(false)
  useEffect(() => { setDismissedError(false) }, [analysisState.error])

  const uploading = analysisState.loading || fileState.uploadStatus === 'uploading'
  const hasResult = result !== null
  const dismissedGhosts = ghosts.filter(g => dismissed.has(g.merchant))
  const activeGhosts = ghosts.filter(g => !dismissed.has(g.merchant))

  return (
    <div className="app">
      {DEV_MODE && <div className="dev-badge">Dev</div>}

      {/* Hero */}
      <header className="hero">
        <div className="hero__icon">
          <GhostIcon size={48} />
        </div>
        <h1 className="hero__headline">Spot the charges that quietly keep billing you.</h1>
        <p className="hero__subtitle">
          Upload a bank file to separate likely forgotten subscriptions from the bills that keep
          coming that you actually expect.
        </p>
      </header>

      {/* Upload */}
      {!hasResult && (
        <section className="upload-section">
          <DropZone onFile={upload} uploading={uploading} />
        </section>
      )}

      {/* File preview + reset controls */}
      {fileState.preview && (
        <div className="file-preview">
          <span className="file-preview__name">{fileState.preview.name}</span>
          <span className="file-preview__meta">
            {fmtSize(fileState.preview.size)} · {fileState.preview.detectedFormat}
          </span>
          {fileState.preview.estimatedRows !== undefined && (
            <span className="file-preview__rows">~{fileState.preview.estimatedRows} rows</span>
          )}
          <div className="file-preview__actions">
            <button className="btn-secondary" onClick={resetFile}>Reset file</button>
            <button className="btn-secondary" onClick={resetAll}>Reset all</button>
          </div>
        </div>
      )}

      {/* Error toast */}
      {analysisState.error && !dismissedError && (
        <div className="error-toast" role="alert" aria-live="assertive">
          <span>{analysisState.error}</span>
          <button
            className="error-toast__close"
            onClick={() => setDismissedError(true)}
            aria-label="Dismiss error"
          >
            ✕
          </button>
        </div>
      )}

      {/* Loading skeleton */}
      {uploading && (
        <div className="skeleton-section" aria-live="polite" aria-label="Loading analysis">
          <div className="skeleton skeleton--title" />
          <div className="skeleton skeleton--row" />
          <div className="skeleton skeleton--row" />
          <div className="skeleton skeleton--row short" />
        </div>
      )}

      {/* Results */}
      {hasResult && !uploading && (
        <div aria-live="polite">
          {/* Summary cards */}
          <section className="summary-cards">
            <div className="stat-card">
              <div className="stat-card__value">{fmt(Math.round(annualGhostCost / 12))}</div>
              <div className="stat-card__label">Estimated monthly ghost cost</div>
              {annualGhostCost > 0 && (
                <div className="stat-card__extra">~{fmt(annualGhostCost)}/year</div>
              )}
            </div>
            <div className="stat-card">
              <div className="stat-card__value">{fmt(result!.totalGhostSpend + result!.totalRegularSpend)}</div>
              <div className="stat-card__label">Total across all repeat charges in this file</div>
            </div>
            <div className="stat-card">
              <div className="stat-card__value">{result!.totalTransactionsAnalyzed}</div>
              <div className="stat-card__label">{result!.totalRecurringCharges} repeat patterns identified</div>
            </div>
          </section>

          {/* Ghost section */}
          <section className="merchant-section merchant-section--ghost">
            <div className="section-header">
              <div className="section-header__left">
                <div className="section-eyebrow">
                  <GhostIcon size={14} /> Ghosts
                </div>
                <h2 className="section-heading">Charges you may have forgotten about</h2>
                <p className="section-intro">Same amount. Same timing. Do you still need these?</p>
              </div>
              {activeGhosts.length > 0 && (
                <div className="section-header__right">
                  <button
                    className="btn-export"
                    onClick={() => exportGhostsCsv(ghosts, dismissed)}
                  >
                    Download list
                  </button>
                  <span className="count-badge">{activeGhosts.length}</span>
                </div>
              )}
            </div>

            {activeGhosts.length > 0 && (
              <div className="callout-banner">
                <GhostIcon size={28} />
                <span>
                  <strong>{activeGhosts.length}</strong> forgotten charge{activeGhosts.length !== 1 ? 's' : ''} quietly
                  costing you ~<strong>{fmt(annualGhostCost)}</strong> per year
                </span>
              </div>
            )}

            {ghosts.length === 0 && (
              <div className="empty-state">
                <GhostIcon size={48} />
                <p>No ghosts found yet — upload a bank file to scan for forgotten charges</p>
              </div>
            )}

            {ghosts.map(g => (
              <MerchantRow
                key={g.merchant}
                m={g}
                dismissed={dismissed}
                onDismiss={dismiss}
                onUndismiss={undismiss}
              />
            ))}

            {dismissedGhosts.length > 0 && (
              <div className="known-charges">
                <span className="known-charges__label">
                  {dismissedGhosts.length} known charge{dismissedGhosts.length !== 1 ? 's' : ''}
                </span>
                {dismissedGhosts.map(g => (
                  <MerchantRow
                    key={g.merchant}
                    m={g}
                    dismissed={dismissed}
                    onUndismiss={undismiss}
                    showDismissed
                  />
                ))}
              </div>
            )}
          </section>

          {/* Regular section */}
          {regulars.length > 0 && (
            <section className="merchant-section merchant-section--regular">
              <div className="section-header">
                <div className="section-header__left">
                  <h2 className="section-heading">Expected bills that keep coming</h2>
                  <p className="section-intro">These look intentional — bills you likely recognise.</p>
                </div>
              </div>
              {regulars.map(r => (
                <MerchantRow key={r.merchant} m={r} dismissed={dismissed} />
              ))}
            </section>
          )}

          {/* Timeline */}
          {result!.recentTransactions.length > 0 && (
            <section className="timeline-section">
              <h3 className="timeline-heading">Recent charges</h3>
              <div className="timeline-grid">
                {result!.recentTransactions.map((tx, i) => (
                  <div key={i} className="timeline-card">
                    <div className="timeline-card__merchant">{tx.description}</div>
                    <div className="timeline-card__amount">{fmt(Math.abs(tx.amount))}</div>
                    <div className="timeline-card__date">{fmtDate(tx.date)}</div>
                  </div>
                ))}
              </div>
            </section>
          )}

          {/* Re-upload */}
          <section className="upload-section upload-section--reupload">
            <DropZone onFile={upload} uploading={uploading} />
          </section>
        </div>
      )}
    </div>
  )
}
