// DO NOT MODIFY — frozen API contract
import type { AnalysisResult, ApiError } from '../types'

const BASE = '/api'

export class GhostbillApiError extends Error {
  constructor(public readonly error: ApiError) {
    super(error.message)
    this.name = 'GhostbillApiError'
  }
}

async function handleResponse<T>(res: Response): Promise<T> {
  if (res.ok) return res.json() as Promise<T>
  let err: ApiError
  try {
    err = await res.json() as ApiError
  } catch {
    err = { message: `HTTP ${res.status}`, code: 'PARSE_ERROR' }
  }
  throw new GhostbillApiError(err)
}

export async function analyzeFile(file: File): Promise<AnalysisResult> {
  const form = new FormData()
  form.append('file', file)
  const res = await fetch(`${BASE}/transactions/analyze`, {
    method: 'POST',
    body: form,
  })
  return handleResponse<AnalysisResult>(res)
}
