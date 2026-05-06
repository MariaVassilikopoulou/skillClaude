import { useState, useCallback } from 'react'

const STORAGE_KEY = 'ghostbill_prev_ghosts'

function load(): string[] {
  try {
    return JSON.parse(localStorage.getItem(STORAGE_KEY) ?? '[]') as string[]
  } catch {
    return []
  }
}

export function usePrevGhosts() {
  const [prevGhostNames] = useState<Set<string>>(() => new Set(load()))

  const saveCurrent = useCallback((currentGhostNames: string[]) => {
    localStorage.setItem(STORAGE_KEY, JSON.stringify(currentGhostNames))
  }, [])

  return { prevGhostNames, saveCurrent }
}
