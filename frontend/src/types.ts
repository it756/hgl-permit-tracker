export type ApiResponse<T> = {
  isSuccess: boolean
  message: string
  data: T | null
  errors: string[]
}

export type User = {
  id: string
  fullName: string
  email: string
  initials: string
  enableNotifications: boolean
  createdAt: string
  lastUpdatedAt: string | null
  roles: string[]
  isPrimaryAdminHr: boolean
  isApproved: boolean
  isActive: boolean
}

export type LoginResult = { accessToken: string; expiresIn: number; user: User }
export type Sex = 'Male' | 'Female'
export type PermitType = 'InvestorPermit' | 'ResidencePermit' | 'EmploymentPermit' | 'BusinessVisa' | 'TemporaryPermit' | 'TemporaryEmploymentPermit'
export type Subsidiary = 'HarvestGroup' | 'Labambam' | 'CalgarthInvestment' | 'HGCLogistics' | 'LPGExtreme' | 'OthnielBrooksInternationalLtd' | 'EjabaliTradingLtd' | 'CaltechLogistics' | 'JolasEnergyLtd' | 'Jara'
export type RenewalDecision = 'Pending' | 'Renew' | 'DoNotRenew'
export type PermitStatus = 'NotSet' | 'Active' | 'Expired'

export type Employee = {
  id: string
  employeeId: string
  fullName: string
  sex: Sex
  permitType: PermitType
  permitExpiryDate: string | null
  permitStatus: PermitStatus
  subsidiary: Subsidiary
  renewalDecision: RenewalDecision | null
  qualifications: string | null
  createdByUserId: string
  createdAt: string
  updatedAt: string | null
  updatedByUserId: string | null
}

export type ArchivedEmployee = Employee & {
  archivedAt: string
  archivedByName: string
}

export type Page<T> = { data: T[]; page: number; pageSize: number; totalCount: number; totalPages: number }
export type EmployeeDashboardSummary = {
  totalEmployees: number
  activePermits: number
  expiringIn1To14Days: number
  expiringIn15To30Days: number
  expiringIn31To60Days: number
  expiredPermits: number
}
export type Notification = { id: string; type: string; title: string; message: string; createdAt: string; readAt: string | null }
export type AuditLog = { id: string; entityType: string; entityId: string; action: string; performedByUserId: string; performedByName: string; performedAt: string; changes: string | null }
export type ReminderScanResult = { processingDateUtc: string; employeesMatched: number; notificationsCreated: number; emailAttempts: number; emailsSent: number; emailFailures: number }
export type Proposal = {
  id: string
  type: string
  status: string
  employeeId: string | null
  employeeRecordId: string | null
  sheetRowNumber: number | null
  databaseValuesJson: string | null
  proposedValuesJson: string | null
  latestDatabaseValuesJson: string | null
  latestProposedValuesJson: string | null
  detectedAt: string
  reviewedAt: string | null
  reviewNote: string | null
}
export type BulkProposalReviewResult = {
  succeededCount: number
  failedCount: number
  rows: {
    proposalId: string
    isSuccess: boolean
    status: string | null
    errors: string[]
  }[]
}
export type SyncPreview = {
  snapshotHash: string
  dataRowCount: number
  modifiedCount: number
  unchangedCount: number
  unmatchedCount: number
  duplicateCount: number
  invalidCount: number
  createdProposalCount: number
  flaggedForReviewCount: number
}

export type ImportPreview = {
  snapshotHash: string
  dataRowCount: number
  readyToCreateCount: number
  possibleExistingEmployeeCount: number
  alreadyImportedCount: number
  invalidCount: number
  duplicateCount: number
  rows: ImportRow[]
}
export type ImportRow = {
  rowNumber: number
  status: string
  employeeId: string | null
  candidateEmployeeId: string | null
  fullName: string | null
  permitExpiryDate: string | null
  errors: string[]
}
export type ImportResult = { createdCount: number; linkedExistingCount: number; failedCount: number }

export const permitTypes: PermitType[] = ['InvestorPermit', 'ResidencePermit', 'EmploymentPermit', 'BusinessVisa', 'TemporaryPermit', 'TemporaryEmploymentPermit']
export const subsidiaries: Subsidiary[] = ['HarvestGroup', 'Labambam', 'CalgarthInvestment', 'HGCLogistics', 'LPGExtreme', 'OthnielBrooksInternationalLtd', 'EjabaliTradingLtd', 'CaltechLogistics', 'JolasEnergyLtd', 'Jara']
export const renewalDecisions: RenewalDecision[] = ['Pending', 'Renew', 'DoNotRenew']

export function label(value: string | null | undefined): string {
  if (!value) return '—'
  return value.replace(/([a-z])([A-Z])/g, '$1 $2')
}
