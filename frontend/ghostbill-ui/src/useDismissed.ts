import { useState, useCallback } from 'react'

const STORAGE_KEY = 'ghostbill_dismissed'

function load(): string[] {
  try {
    return JSON.parse(localStorage.getItem(STORAGE_KEY) ?? '[]') as string[]
  } catch {
    return []
  }
}

export function useDismissed() {
  const [dismissed, setDismissed] = useState<Set<string>>(() => new Set(load()))

  const dismiss = useCallback((merchant: string) => {
    setDismissed(prev => {
      const next = new Set(prev)
      next.add(merchant)
      localStorage.setItem(STORAGE_KEY, JSON.stringify([...next]))
      return next
    })
  }, [])

  const undismiss = useCallback((merchant: string) => {
    setDismissed(prev => {
      const next = new Set(prev)
      next.delete(merchant)
      localStorage.setItem(STORAGE_KEY, JSON.stringify([...next]))
      return next
    })
  }, [])

  return { dismissed, dismiss, undismiss }
}
