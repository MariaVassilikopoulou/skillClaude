import { useState, useRef, useCallback } from 'react'
import { analyzeFile, GhostbillApiError } from './services/api'
import type { AnalysisResult, UploadStatus, FilePreview } from './types'

interface FileState {
  selectedFile: File | null
  preview: FilePreview | null
  uploadStatus: UploadStatus
}

interface AnalysisState {
  loading: boolean
  result: AnalysisResult | null
  error: string | null
}

function detectFormat(file: File): string {
  const ext = file.name.split('.').pop()?.toLowerCase() ?? ''
  const map: Record<string, string> = { csv: 'CSV', xlsx: 'XLSX', json: 'JSON', pdf: 'PDF' }
  return map[ext] ?? ext.toUpperCase()
}

async function estimateRows(file: File, format: string): Promise<number | undefined> {
  if (format !== 'CSV' && format !== 'JSON') return undefined
  // Read first 64 KB to estimate
  const slice = file.slice(0, 65536)
  const text = await slice.text()
  if (format === 'CSV') {
    // Count non-empty lines minus 1 for header (approximate)
    const lines = text.split('\n').filter(l => l.trim().length > 0)
    return Math.max(0, lines.length - 1)
  }
  if (format === 'JSON') {
    // Count array items by counting opening braces at depth 1
    const matches = text.match(/\{/g)
    return matches ? matches.length : undefined
  }
  return undefined
}

export function useFileUpload() {
  const [fileState, setFileState] = useState<FileState>({
    selectedFile: null,
    preview: null,
    uploadStatus: 'idle',
  })
  const [analysisState, setAnalysisState] = useState<AnalysisState>({
    loading: false,
    result: null,
    error: null,
  })
  const requestIdRef = useRef(0)
  const controllerRef = useRef<AbortController | null>(null)

  const upload = useCallback(async (file: File) => {
    controllerRef.current?.abort()
    const id = ++requestIdRef.current
    const controller = new AbortController()
    controllerRef.current = controller

    const format = detectFormat(file)
    const rows = await estimateRows(file, format)
    setFileState({
      selectedFile: file,
      preview: { name: file.name, size: file.size, detectedFormat: format, estimatedRows: rows },
      uploadStatus: 'uploading',
    })
    setAnalysisState({ loading: true, result: null, error: null })

    try {
      const result = await analyzeFile(file)
      if (id !== requestIdRef.current) return
      setFileState(prev => ({ ...prev, uploadStatus: 'done' }))
      setAnalysisState({ loading: false, result, error: null })
    } catch (err) {
      if (id !== requestIdRef.current) return
      if (err instanceof GhostbillApiError) {
        setAnalysisState({ loading: false, result: null, error: err.error.message })
      } else {
        setAnalysisState({ loading: false, result: null, error: 'Unexpected error. Please try again.' })
      }
      setFileState(prev => ({ ...prev, uploadStatus: 'error' }))
    }
  }, [])

  const resetFile = useCallback(() => {
    setFileState({ selectedFile: null, preview: null, uploadStatus: 'idle' })
  }, [])

  const resetAll = useCallback(() => {
    controllerRef.current?.abort()
    setFileState({ selectedFile: null, preview: null, uploadStatus: 'idle' })
    setAnalysisState({ loading: false, result: null, error: null })
  }, [])

  return { fileState, analysisState, upload, resetFile, resetAll }
}
