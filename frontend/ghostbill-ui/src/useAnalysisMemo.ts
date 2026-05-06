import { useMemo } from 'react'
import type { AnalysisResult, MerchantSummary } from './types'

export interface MerchantRowModel extends MerchantSummary {
  rank: number
  annualCost: number
  monthsRunning: number
  isNewGhost: boolean
  isNewThisUpload: boolean
}

function daysSince(dateStr: string): number {
  const ms = Date.now() - new Date(dateStr).getTime()
  return Math.floor(ms / (1000 * 60 * 60 * 24))
}

export function useAnalysisMemo(
  result: AnalysisResult | null,
  prevGhostNames: Set<string>,
) {
  return useMemo(() => {
    if (!result) return { ghosts: [], regulars: [], annualGhostCost: 0 }

    const sorted = [...result.merchants].sort(
      (a, b) => b.totalAmount - a.totalAmount || a.merchant.localeCompare(b.merchant),
    )

    let rank = 0
    const enrich = (m: MerchantSummary): MerchantRowModel => {
      rank++
      return {
        ...m,
        rank,
        annualCost: Math.round(m.averageAmount * (365 / m.cadenceDays)),
        monthsRunning: Math.max(1, Math.round((m.occurrences * m.cadenceDays) / 30)),
        isNewGhost: m.classification === 'ghost' && daysSince(m.firstChargeDate) <= 60,
        isNewThisUpload:
          m.classification === 'ghost' &&
          prevGhostNames.size > 0 &&
          !prevGhostNames.has(m.merchant),
      }
    }

    const ghosts = sorted.filter(m => m.classification === 'ghost').map(enrich)
    const regulars = sorted.filter(m => m.classification === 'regular').map(enrich)
    const annualGhostCost = ghosts.reduce((s, m) => s + m.annualCost, 0)

    return { ghosts, regulars, annualGhostCost }
  }, [result, prevGhostNames])
}
