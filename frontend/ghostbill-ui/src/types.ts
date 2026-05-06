export interface Transaction {
  date: string
  description: string
  amount: number
}

export interface MerchantSummary {
  merchant: string
  occurrences: number
  totalAmount: number
  averageAmount: number
  minAmount: number
  maxAmount: number
  cadenceDays: number
  firstChargeDate: string
  lastChargeDate: string
  classification: 'ghost' | 'regular'
  transactions: Transaction[]
}

export interface AnalysisResult {
  merchants: MerchantSummary[]
  totalTransactionsAnalyzed: number
  totalRecurringCharges: number
  totalGhostSpend: number
  totalRegularSpend: number
  recentTransactions: Transaction[]
}

export interface ApiError {
  message: string
  code: 'INVALID_FILE' | 'UNSUPPORTED_FORMAT' | 'PARSE_ERROR' | 'NO_DATA_FOUND'
  details?: string
}

export type UploadStatus = 'idle' | 'uploading' | 'done' | 'error'

export interface FilePreview {
  name: string
  size: number
  detectedFormat: string
  estimatedRows?: number
}
