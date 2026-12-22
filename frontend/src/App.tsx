import { useCallback, useEffect, useRef, useState } from 'react'
import type { FormEvent, ReactNode } from 'react'
import { ApiError, apiRequest, downloadFile, resumeSession, setAccessToken, signIn, signOut } from './api'
import type { ArchivedEmployee, AuditLog, BulkProposalReviewResult, Employee, EmployeeDashboardSummary, ImportPreview, ImportResult, LoginResult, Notification, Page, Proposal, ReminderScanResult, RenewalDecision, Sex, Subsidiary, SyncPreview, User } from './types'
import { label, permitTypes, renewalDecisions, subsidiaries } from './types'
import './App.css'

type ToastMessage = { tone: 'success' | 'error'; text: string }
type View = 'overview' | 'employees' | 'sheet' | 'notifications' | 'audit' | 'users'
type Route = View | 'root' | 'auth' | 'reset-password' | 'not-found'
const viewIds: readonly string[] = ['overview', 'employees', 'sheet', 'notifications', 'audit', 'users']
let loginEmailInMemory = ''

type PasswordResetLink = { email: string; token: string }

function normalizePath(pathname: string): string {
  const normalized = pathname.replace(/\/+$/, '')
  return normalized || '/'
}

function routeFromPath(pathname: string): Route {
  const normalized = normalizePath(pathname)
  if (normalized === '/') return 'root'
  if (normalized === '/auth') return 'auth'
  if (normalized === '/reset-password') return 'reset-password'
  const view = normalized.slice(1)
  return isView(view) ? view : 'not-found'
}

function pathForRoute(route: Route, currentPath: string): string {
  if (route === 'root') return '/'
  if (route === 'auth') return '/auth'
  if (route === 'reset-password') return '/reset-password'
  if (isView(route)) return `/${route}`
  return normalizePath(currentPath)
}

function passwordResetFromSearch(search: string): PasswordResetLink {
  const parameters = new URLSearchParams(search)
  return {
    email: parameters.get('email') ?? '',
    token: parameters.get('token') ?? '',
  }
}

function isView(value: string): value is View {
  return viewIds.includes(value)
}

function errorText(error: unknown): string {
  if (error instanceof ApiError) return error.details.length > 0 ? error.details.join(' ') : error.message
  return error instanceof Error ? error.message : 'Something went wrong. Please try again.'
}

function App() {
  const [user, setUser] = useState<User | null>(null)
  const [route, setRoute] = useState<Route>(() => routeFromPath(window.location.pathname))
  const [resetLink, setResetLink] = useState(() =>
    routeFromPath(window.location.pathname) === 'reset-password'
      ? passwordResetFromSearch(window.location.search)
      : null)
  const [loading, setLoading] = useState(() =>
    routeFromPath(window.location.pathname) !== 'reset-password')
  const [toast, setToast] = useState<ToastMessage | null>(null)
  const sessionRestoreStarted = useRef(false)

  const notify = useCallback((text: string, tone: ToastMessage['tone'] = 'success') => {
    setToast({ text, tone })
    window.setTimeout(() => setToast(null), 4200)
  }, [])

  const navigateToPath = useCallback((path: string, replace = false) => {
    const targetPath = normalizePath(path)
    const samePath = normalizePath(window.location.pathname) === targetPath
    if (replace || samePath)
      window.history.replaceState(window.history.state, '', targetPath)
    else
      window.history.pushState(window.history.state, '', targetPath)

    const nextRoute = routeFromPath(targetPath)
    setRoute(nextRoute)
    if (nextRoute !== 'reset-password') setResetLink(null)
  }, [])

  const navigateToView = useCallback(
    (view: View, replace = false) => navigateToPath(`/${view}`, replace),
    [navigateToPath],
  )

  useEffect(() => {
    const canonicalPath = pathForRoute(route, window.location.pathname)
    const canonicalSearch = route === 'reset-password' ? '' : window.location.search
    window.history.replaceState(
      window.history.state,
      '',
      `${canonicalPath}${canonicalSearch}`,
    )

    if (route === 'reset-password') {
      if (!sessionRestoreStarted.current) setLoading(false)
      return
    }
    if (sessionRestoreStarted.current) return

    sessionRestoreStarted.current = true
    setLoading(true)
    resumeSession()
      .then(session => { if (session) setUser(session.user) })
      .finally(() => setLoading(false))
  }, [route])

  useEffect(() => {
    const onExpired = () => { setUser(null); notify('Your session ended. Please sign in again.', 'error') }
    window.addEventListener('session-expired', onExpired)
    return () => window.removeEventListener('session-expired', onExpired)
  }, [notify])

  useEffect(() => {
    const onPopState = () => {
      const nextRoute = routeFromPath(window.location.pathname)
      const nextPath = pathForRoute(nextRoute, window.location.pathname)
      setRoute(nextRoute)
      if (nextRoute === 'reset-password') {
        setResetLink(passwordResetFromSearch(window.location.search))
        window.history.replaceState(window.history.state, '', nextPath)
      } else {
        setResetLink(null)
        window.history.replaceState(
          window.history.state,
          '',
          `${nextPath}${window.location.search}`,
        )
      }
    }
    window.addEventListener('popstate', onPopState)
    return () => window.removeEventListener('popstate', onPopState)
  }, [])

  useEffect(() => {
    if (loading) return

    let redirectPath: string | null = null
    if (route === 'root') {
      redirectPath = user ? '/overview' : '/auth'
    } else if (route === 'auth' && user) {
      redirectPath = '/overview'
    } else if (isView(route)) {
      if (!user) redirectPath = '/auth'
      else if ((route === 'audit' || route === 'users') && !user.roles.includes('Admin HR'))
        redirectPath = '/overview'
    }

    if (redirectPath) navigateToPath(redirectPath, true)
  }, [loading, navigateToPath, route, user])

  const handleLogin = (session: LoginResult) => {
    setAccessToken(session.accessToken)
    setUser(session.user)
    navigateToPath('/overview', true)
    notify(`Welcome back, ${session.user.fullName.split(' ')[0]}.`)
  }

  const handleLogout = async () => {
    await signOut().catch(() => undefined)
    setAccessToken(null)
    setUser(null)
    navigateToPath('/auth', true)
  }

  const cancelPasswordReset = () => {
    setResetLink(null)
    navigateToPath('/auth', true)
  }

  const handlePasswordResetComplete = () => {
    setAccessToken(null)
    setUser(null)
    setResetLink(null)
    navigateToPath('/auth', true)
    notify('Your password has been reset. Please sign in.')
  }

  if (route === 'reset-password') {
    return <><LoginScreen
      resetLink={resetLink ?? { email: '', token: '' }}
      onCancelPasswordReset={cancelPasswordReset}
      onPasswordResetComplete={handlePasswordResetComplete}
      onLogin={handleLogin}
      notify={notify}
    /><Toast toast={toast} /></>
  }
  if (route === 'not-found') {
    return <NotFoundPage
      onContinue={() => navigateToPath(user ? '/overview' : '/auth', true)}
      isAuthenticated={user !== null}
    />
  }
  if (loading) return <div className="boot-screen"><div className="brand-mark">P</div><span>Loading your workspace…</span></div>
  if (route === 'root' ||
      (route === 'auth' && user !== null) ||
      (isView(route) && (!user ||
        ((route === 'audit' || route === 'users') && !user.roles.includes('Admin HR'))))) {
    return <div className="boot-screen"><div className="brand-mark">P</div><span>Loading your workspace…</span></div>
  }

  if (route === 'auth') return <><LoginScreen onLogin={handleLogin} notify={notify} /><Toast toast={toast} /></>
  if (isView(route) && user) {
    return <Workspace user={user} view={route} navigate={navigateToView} toast={toast} onLogout={handleLogout} notify={notify} />
  }

  return <NotFoundPage
    onContinue={() => navigateToPath(user ? '/overview' : '/auth', true)}
    isAuthenticated={user !== null}
  />
}

function NotFoundPage({ onContinue, isAuthenticated }: { onContinue: () => void; isAuthenticated: boolean }) {
  return <main className="boot-screen">
    <div className="brand-mark">P</div>
    <strong>Page not found</strong>
    <span>The address does not match an available page.</span>
    <button className="button button-primary" onClick={onContinue}>
      {isAuthenticated ? 'Go to Overview' : 'Go to Sign in'}
    </button>
  </main>
}

function LoginScreen({
  onLogin,
  notify,
  resetLink = null,
  onCancelPasswordReset,
  onPasswordResetComplete,
}: {
  onLogin: (session: LoginResult) => void
  notify: (text: string, tone?: ToastMessage['tone']) => void
  resetLink?: PasswordResetLink | null
  onCancelPasswordReset?: () => void
  onPasswordResetComplete?: () => void
}) {
  const [mode, setMode] = useState<'login' | 'register' | 'forgot' | 'reset'>(resetLink ? 'reset' : 'login')
  const [submitting, setSubmitting] = useState(false)
  const [fullName, setFullName] = useState('')
  const [email, setEmail] = useState(resetLink?.email ?? loginEmailInMemory)
  const [password, setPassword] = useState('')
  const [confirmPassword, setConfirmPassword] = useState('')
  const [error, setError] = useState(
    resetLink && (!resetLink.email || !resetLink.token)
      ? 'This password reset link is incomplete. Request a new reset link.'
      : '',
  )
  const [successMessage, setSuccessMessage] = useState('')
  const registering = mode === 'register'
  const resetting = mode === 'reset'
  const resetLinkIsIncomplete = resetting && (!resetLink?.email || !resetLink.token)

  const submit = async (event: FormEvent) => {
    event.preventDefault()
    setError('')
    setSuccessMessage('')
    if (resetLinkIsIncomplete) {
      setError('This password reset link is incomplete. Request a new reset link.')
      return
    }
    if (resetting && password !== confirmPassword) {
      setError('The passwords do not match.')
      return
    }

    setSubmitting(true)
    try {
      if (mode === 'forgot') {
        await apiRequest<boolean>('/Auth/forgot-password', {
          method: 'POST',
          body: JSON.stringify({ email }),
        }, false)
        setSuccessMessage('If an approved account matches that email, password reset instructions will be sent.')
      } else if (resetting) {
        await apiRequest<boolean>('/Auth/reset-password', {
          method: 'POST',
          body: JSON.stringify({
            email: resetLink!.email,
            token: resetLink!.token,
            newPassword: password,
            confirmPassword,
          }),
        }, false)
        onPasswordResetComplete?.()
      } else if (registering) {
        await apiRequest<User>('/Auth/register', {
          method: 'POST',
          body: JSON.stringify({ fullName, email, password, confirmPassword }),
        }, false)
        setMode('login')
        setPassword('')
        setConfirmPassword('')
        notify('Your account request was submitted. An Admin HR must approve it before you can sign in.')
      } else {
        onLogin(await signIn(email, password))
      }
    } catch (cause) {
      const message = errorText(cause)
      setError(message)
      notify(message, 'error')
    } finally {
      setSubmitting(false)
    }
  }

  const title = mode === 'register'
    ? 'Create your account'
    : mode === 'forgot'
      ? 'Forgot your password?'
      : mode === 'reset'
        ? 'Choose a new password'
        : 'Sign in to your workspace'
  const subheading = mode === 'register'
    ? 'Use your Harvest Group work email. An Admin HR must approve your account before you can sign in.'
    : mode === 'forgot'
      ? 'Enter your work email. If an approved account matches, we will send password reset instructions.'
      : mode === 'reset'
        ? 'Choose a new password for your Permit Tracker account.'
        : 'Enter your work credentials to continue.'

  return <div className="auth-layout">
    <section className="auth-visual">
      <div className="auth-brand"><Brand /></div>
      <div className="auth-pitch">
        <div className="eyebrow light-eyebrow"><span className="live-dot" /> HARVEST GROUP · PEOPLE OPERATIONS</div>
        <h1>Keep every permit<br /><em>in good standing.</em></h1>
        <p>A clearer view of your workforce, permit timelines and the actions that need attention.</p>
      </div>
      <div className="auth-foot"><span>Permit Tracker</span><span>Secure HR workspace</span></div>
    </section>
    <section className="auth-panel">
      <div className="auth-form-wrap">
        <div className="mobile-brand"><Brand /></div>
        <div className="eyebrow">{registering ? 'GET STARTED' : resetting ? 'PASSWORD RESET' : mode === 'forgot' ? 'ACCOUNT RECOVERY' : 'WELCOME BACK'}</div>
        <h2>{title}</h2>
        <p className="subheading">{subheading}</p>
        {error && <div className="inline-error" role="alert">{error}</div>}
        {successMessage && <div className="inline-success" role="status">{successMessage}</div>}
        <form className="form-stack" onSubmit={submit}>
          {registering && <label>Full name<input autoComplete="name" value={fullName} onChange={event => setFullName(event.target.value)} placeholder="Your full name" required /></label>}
          {mode !== 'reset' && <label>Work email<input type="email" autoComplete="email" value={email} onChange={event => { setEmail(event.target.value); loginEmailInMemory = event.target.value }} placeholder="name@harvestgl.net" required /></label>}
          {resetting && <label>Work email<input type="email" autoComplete="email" value={email} readOnly /></label>}
          {(mode === 'login' || registering || resetting) && <label>{resetting ? 'New password' : 'Password'}<input type="password" autoComplete={registering || resetting ? 'new-password' : 'current-password'} value={password} onChange={event => setPassword(event.target.value)} placeholder={resetting ? 'Enter a new password' : 'Enter your password'} required minLength={registering || resetting ? 8 : undefined} /></label>}
          {(registering || resetting) && <label>Confirm password<input type="password" autoComplete="new-password" value={confirmPassword} onChange={event => setConfirmPassword(event.target.value)} placeholder="Re-enter your password" required /></label>}
          <button className="button button-primary button-wide" disabled={submitting || resetLinkIsIncomplete}>{submitting ? 'Please wait…' : registering ? 'Create account' : mode === 'forgot' ? 'Send reset instructions' : resetting ? 'Reset password' : 'Sign in'}<span aria-hidden="true">↗</span></button>
        </form>
        {mode === 'login' && <>
          <div className="auth-switch">Forgot your password? <button type="button" onClick={() => { setMode('forgot'); setError(''); setSuccessMessage('') }}>Reset password</button></div>
          <div className="auth-switch">New to the system? <button type="button" onClick={() => { setMode('register'); setError('') }}>Create an HR account</button></div>
        </>}
        {mode === 'register' && <div className="auth-switch">Already have an account? <button type="button" onClick={() => { setMode('login'); setError('') }}>Sign in</button></div>}
        {(mode === 'forgot' || resetting) && <div className="auth-switch">Remembered your password? <button type="button" onClick={() => {
          if (resetting) onCancelPasswordReset?.()
          else setMode('login')
          setError('')
          setSuccessMessage('')
        }}>Back to sign in</button></div>}
        <div className="auth-note"><span className="lock-icon">▣</span> Your session is protected with secure sign-in.</div>
      </div>
      <div className="auth-copyright">© {new Date().getFullYear()} Harvest Group · Internal use only</div>
    </section>
  </div>
}

function Brand() {
  return <div className="brand"><span className="brand-mark">P</span><span className="brand-copy"><strong>PERMIT</strong><small>TRACKER</small></span></div>
}

function Workspace({
  user,
  view,
  navigate,
  toast,
  onLogout,
  notify,
}: {
  user: User
  view: View
  navigate: (view: View) => void
  toast: ToastMessage | null
  onLogout: () => void
  notify: (text: string, tone?: ToastMessage['tone']) => void
}) {
  const isAdmin = user.roles.includes('Admin HR')
  const [unread, setUnread] = useState(0)

  const nav: { id: View; label: string; icon: string; admin?: boolean }[] = [
    { id: 'overview', label: 'Overview', icon: '▦' },
    { id: 'employees', label: 'Employees', icon: '♙' },
    { id: 'sheet', label: 'Sheet sync', icon: '↔' },
    { id: 'notifications', label: 'Notifications', icon: '♧' },
    { id: 'audit', label: 'Audit history', icon: '◷', admin: true },
    { id: 'users', label: 'User access', icon: '♧', admin: true },
  ]

  const title = nav.find(item => item.id === view)?.label ?? 'Overview'
  return <div className="workspace">
    <aside className="sidebar">
      <div className="sidebar-brand"><Brand /></div>
      <div className="sidebar-section-label">WORKSPACE</div>
      <nav className="main-nav" aria-label="Main navigation">
        {nav.filter(item => !item.admin || isAdmin).map(item => <button key={item.id} className={`nav-item ${view === item.id ? 'selected' : ''}`} onClick={() => navigate(item.id)}>
          <span className="nav-icon">{item.icon}</span><span>{item.label}</span>
          {item.id === 'notifications' && unread > 0 && <span className="nav-count">{unread > 9 ? '9+' : unread}</span>}
          {item.id === 'users' && <span className="admin-tag">ADMIN</span>}
        </button>)}
      </nav>
      <div className="sidebar-bottom">
        <div className="sidebar-help"><span className="help-glyph">?</span><div><strong>Need a hand?</strong><small>Contact your system administrator</small></div></div>
        <div className="sidebar-version">PERMIT TRACKER <span>v1.0</span></div>
      </div>
    </aside>
    <div className="app-column">
      <header className="topbar">
        <div className="mobile-brand"><Brand /></div>
        <div className="breadcrumb"><span>Workspace</span><b>/</b><strong>{title}</strong></div>
        <div className="topbar-actions">
          <button className="icon-button notification-shortcut" aria-label="Open notifications" onClick={() => navigate('notifications')}><span>♧</span>{unread > 0 && <i />}</button>
          <div className="topbar-divider" />
          <div className="user-chip"><span className="avatar">{user.initials || user.fullName.slice(0, 1)}</span><span className="user-chip-copy"><strong>{user.fullName}</strong><small>{isAdmin ? user.isPrimaryAdminHr ? 'Primary Admin HR' : 'Admin HR' : 'HR'}</small></span></div>
          <button className="logout-button" onClick={onLogout} title="Sign out" aria-label="Sign out">↗</button>
        </div>
      </header>
      <main className="content-area">
        {view === 'overview' && <Overview user={user} unread={unread} onUnreadChange={setUnread} navigate={navigate} notify={notify} />}
        {view === 'employees' && <EmployeesPage notify={notify} />}
        {view === 'sheet' && <SheetPage isAdmin={isAdmin} notify={notify} />}
        {view === 'notifications' && <NotificationsPage isAdmin={isAdmin} unread={unread} notify={notify} onUnreadChange={setUnread} />}
        {view === 'audit' && isAdmin && <AuditPage notify={notify} />}
        {view === 'users' && isAdmin && <UsersPage user={user} notify={notify} />}
      </main>
    </div>
    <Toast toast={toast} />
  </div>
}

function PageHeading({ eyebrow, title, description, action }: { eyebrow: string; title: string; description: string; action?: ReactNode }) {
  return <div className="page-heading"><div><div className="eyebrow">{eyebrow}</div><h1>{title}</h1><p>{description}</p></div>{action && <div className="heading-actions">{action}</div>}</div>
}

function Overview({ user, unread, onUnreadChange, navigate, notify }: { user: User; unread: number; onUnreadChange: (count: number) => void; navigate: (view: View) => void; notify: (text: string, tone?: ToastMessage['tone']) => void }) {
  const [employees, setEmployees] = useState<Employee[]>([])
  const [summary, setSummary] = useState<EmployeeDashboardSummary | null>(null)
  const [loading, setLoading] = useState(true)
  const [pending, setPending] = useState(0)

  useEffect(() => {
    let active = true
    const load = async () => {
      try {
        const [employeePage, employeeSummary] = await Promise.all([
          apiRequest<Page<Employee>>('/Employees?page=1&pageSize=5'),
          apiRequest<EmployeeDashboardSummary>('/Employees/dashboard-summary'),
        ])
        if (!active) return
        setEmployees(employeePage.data)
        setSummary(employeeSummary)
        setLoading(false)

        const optionalResults = await Promise.allSettled([
          apiRequest<number>('/notifications/unread-count'),
          apiRequest<Proposal[]>('/employee-sheet-sync/proposals?status=PendingReview'),
        ])
        if (!active) return
        const errors: string[] = []
        const [unreadResult, proposalsResult] = optionalResults
        if (unreadResult.status === 'fulfilled') onUnreadChange(unreadResult.value)
        else errors.push(errorText(unreadResult.reason))
        if (proposalsResult.status === 'fulfilled') setPending(proposalsResult.value.length)
        else errors.push(errorText(proposalsResult.reason))
        if (errors.length) notify(errors.join(' '), 'error')
      } catch (error) {
        if (active) notify(errorText(error), 'error')
      } finally {
        if (active) setLoading(false)
      }
    }
    void load()
    return () => { active = false }
  }, [notify, onUnreadChange])

  const recent = employees
  return <>
    <PageHeading eyebrow="YOUR WORKSPACE" title={`Good ${greeting()}, ${user.fullName.split(' ')[0]}`} description="A clear view of your permit portfolio and the actions that need your attention." action={<button className="button button-primary" onClick={() => navigate('employees')}><span>＋</span> Add employee</button>} />
    <div className="stat-grid">
      <StatCard label="Total employees" value={loading || !summary ? '—' : summary.totalEmployees.toLocaleString()} caption="Across your subsidiaries" icon="♙" tone="blue" />
      <StatCard label="Active permits" value={loading || !summary ? '—' : summary.activePermits.toLocaleString()} caption="Valid on their expiry date" icon="✓" tone="green" />
      <StatCard label="1–14 Days" value={loading || !summary ? '—' : summary.expiringIn1To14Days.toLocaleString()} caption="1 to 14 days remaining · Critical" icon="!" tone="red" onClick={() => { window.sessionStorage.setItem('employeeExpiryRange', 'Days1To14'); navigate('employees') }} />
      <StatCard label="15–30 Days" value={loading || !summary ? '—' : summary.expiringIn15To30Days.toLocaleString()} caption="15 to 30 days remaining · High priority" icon="◷" tone="amber" onClick={() => { window.sessionStorage.setItem('employeeExpiryRange', 'Days15To30'); navigate('employees') }} />
      <StatCard label="31–60 Days" value={loading || !summary ? '—' : summary.expiringIn31To60Days.toLocaleString()} caption="31 to 60 days remaining · Upcoming expiry" icon="◷" tone="amber" onClick={() => { window.sessionStorage.setItem('employeeExpiryRange', 'Days31To60'); navigate('employees') }} />
      <StatCard label="Expired permits" value={loading || !summary ? '—' : summary.expiredPermits.toLocaleString()} caption="Follow up required" icon="!" tone="red" />
    </div>
    <div className="overview-grid">
      <section className="surface recent-panel">
        <div className="panel-heading"><div><h2>Employee overview</h2><p>Recently added to the permit register</p></div><button className="text-button" onClick={() => navigate('employees')}>View all <span>→</span></button></div>
        {loading ? <Loading /> : recent.length === 0 ? <EmptyState title="No employee records yet" description="Add your first employee to start tracking permits." action={<button className="button button-primary" onClick={() => navigate('employees')}>Add employee</button>} /> : <EmployeeTable employees={recent} />}
      </section>
      <section className="surface attention-panel">
        <div className="panel-heading"><div><h2>Needs attention</h2><p>Items waiting for action</p></div><span className="attention-symbol">↗</span></div>
        <button className="attention-row" onClick={() => navigate('sheet')}><span className="attention-icon icon-violet">↔</span><span><strong>Sheet changes to review</strong><small>Changes from your connected sheet</small></span><b>{pending}</b></button>
        <button className="attention-row" onClick={() => navigate('notifications')}><span className="attention-icon icon-yellow">♧</span><span><strong>Unread notifications</strong><small>System alerts and reminders</small></span><b>{unread}</b></button>
        <div className="quick-action-card"><span className="quick-action-mark">＋</span><div><strong>Keep records current</strong><p>Update renewal decisions and permit details from the employee register.</p><button className="text-button" onClick={() => navigate('employees')}>Open employee register <span>→</span></button></div></div>
      </section>
    </div>
    <div className="footer-note">Permit dates are evaluated daily. A permit is considered active through its expiry date.</div>
  </>
}

function greeting() {
  const hour = new Date().getHours()
  return hour < 12 ? 'morning' : hour < 17 ? 'afternoon' : 'evening'
}

function StatCard({ label: title, value, caption, icon, tone, onClick }: { label: string; value: string; caption: string; icon: string; tone: string; onClick?: () => void }) {
  return <div className={`surface stat-card${onClick ? ' stat-card-clickable' : ''}`} onClick={onClick} role={onClick ? 'button' : undefined} tabIndex={onClick ? 0 : undefined} onKeyDown={onClick ? event => { if (event.key === 'Enter' || event.key === ' ') onClick() } : undefined}><div className={`stat-icon stat-${tone}`}>{icon}</div><div className="stat-label">{title}</div><div className="stat-value">{value}</div><div className="stat-caption">{caption}</div></div>
}

function EmployeesPage({ notify }: { notify: (text: string, tone?: ToastMessage['tone']) => void }) {
  const [employees, setEmployees] = useState<Employee[]>([])
  const [archivedEmployees, setArchivedEmployees] = useState<ArchivedEmployee[]>([])
  const [registerSection, setRegisterSection] = useState<'active' | 'archived'>('active')
  const [page, setPage] = useState(1)
  const [pageCount, setPageCount] = useState(1)
  const [total, setTotal] = useState(0)
  const [search, setSearch] = useState('')
  const [query, setQuery] = useState('')
  const [statusFilter, setStatusFilter] = useState<'all' | 'active' | 'expired'>('all')
  const [expiryRange, setExpiryRange] = useState<'all' | 'Days1To14' | 'Days15To30' | 'Days31To60'>(() => {
    const stored = window.sessionStorage.getItem('employeeExpiryRange')
    window.sessionStorage.removeItem('employeeExpiryRange')
    return stored === 'Days1To14' || stored === 'Days15To30' || stored === 'Days31To60' ? stored : 'all'
  })
  const [loading, setLoading] = useState(true)
  const loadRequestId = useRef(0)
  const [dialog, setDialog] = useState<Employee | 'create' | null>(null)
  const [saving, setSaving] = useState(false)
  const [archivingId, setArchivingId] = useState<string | null>(null)
  const [unarchivingId, setUnarchivingId] = useState<string | null>(null)
  const load = useCallback(async () => {
    const requestId = ++loadRequestId.current
    setLoading(true)
    try {
      const params = new URLSearchParams({ page: String(page), pageSize: '10' })
      if (query.trim()) params.set('searchTerm', query.trim())
      if (registerSection === 'active') {
        if (statusFilter !== 'all') params.set('permitStatus', statusFilter === 'active' ? 'Active' : 'Expired')
        if (expiryRange !== 'all') params.set('expiryRange', expiryRange)
        const result = await apiRequest<Page<Employee>>(`/Employees?${params}`)
        if (requestId !== loadRequestId.current) return
        setEmployees(result.data)
        setTotal(result.totalCount)
        setPageCount(Math.max(result.totalPages, 1))
      } else {
        const result = await apiRequest<Page<ArchivedEmployee>>(`/Employees/archived?${params}`)
        if (requestId !== loadRequestId.current) return
        setArchivedEmployees(result.data)
        setTotal(result.totalCount)
        setPageCount(Math.max(result.totalPages, 1))
      }
    } catch (error) {
      if (requestId === loadRequestId.current) notify(errorText(error), 'error')
    } finally {
      if (requestId === loadRequestId.current) setLoading(false)
    }
  }, [page, query, statusFilter, expiryRange, registerSection, notify])

  useEffect(() => {
    void load()
    return () => { loadRequestId.current += 1 }
  }, [load])
  useEffect(() => {
    const timer = window.setTimeout(() => { setPage(1); setQuery(search) }, 300)
    return () => window.clearTimeout(timer)
  }, [search])

  const currentPageCount = registerSection === 'active' ? employees.length : archivedEmployees.length
  const paginationSummary = `Showing ${currentPageCount ? (page - 1) * 10 + 1 : 0}–${Math.min(page * 10, total)} of ${total}`

  const saveEmployee = async (values: EmployeeFormValue) => {
    setSaving(true)
    try {
      const body = JSON.stringify(values)
      if (dialog && dialog !== 'create') {
        await apiRequest<Employee>(`/Employees/${dialog.id}`, { method: 'PUT', body })
        notify('Employee record updated.')
      } else {
        await apiRequest<Employee>('/Employees', { method: 'POST', body })
        notify('Employee added. The employee ID was generated automatically.')
      }
      setDialog(null)
      await load()
    } catch (error) { notify(errorText(error), 'error') }
    finally { setSaving(false) }
  }

  const archiveEmployee = async (employee: Employee) => {
    const confirmed = window.confirm(
      `Archive ${employee.fullName} (${employee.employeeId})? The record will be hidden from the active employee register but retained for audit purposes.`,
    )
    if (!confirmed) return

    setArchivingId(employee.id)
    try {
      await apiRequest<void>(`/Employees/${employee.id}`, { method: 'DELETE' })
      notify(`Employee ${employee.employeeId} archived.`)
      if (employees.length === 1 && page > 1) setPage(current => current - 1)
      else await load()
    } catch (error) {
      notify(errorText(error), 'error')
    } finally {
      setArchivingId(null)
    }
  }

  const unarchiveEmployee = async (employee: ArchivedEmployee) => {
    const confirmed = window.confirm(
      `Restore ${employee.fullName} (${employee.employeeId}) to the active employee register?`,
    )
    if (!confirmed) return

    setUnarchivingId(employee.id)
    try {
      await apiRequest<void>(`/Employees/${employee.id}/unarchive`, { method: 'POST' })
      notify(`Employee ${employee.employeeId} restored to the active register.`)
      if (archivedEmployees.length === 1 && page > 1) setPage(current => current - 1)
      else await load()
    } catch (error) {
      notify(errorText(error), 'error')
    } finally {
      setUnarchivingId(null)
    }
  }

  const exportEmployees = async () => {
    try { await downloadFile('/Employees/export', `Employees_${new Date().toISOString().slice(0, 10)}.xlsx`); notify('Excel export downloaded.') }
    catch (error) { notify(errorText(error), 'error') }
  }

  return <>
    <PageHeading eyebrow="PEOPLE DIRECTORY" title={registerSection === 'active' ? 'Employee register' : 'Archived employees'} description={registerSection === 'active' ? 'Manage employee details and keep permit information up to date.' : 'Review archived employee records and restore them when needed.'} action={registerSection === 'active' && <><button className="button button-secondary" onClick={exportEmployees}><span>↓</span> Export Excel</button><button className="button button-primary" onClick={() => setDialog('create')}><span>＋</span> Add employee</button></>} />
    <section className="surface register-panel">
      <div className="filter-tabs register-tabs" role="tablist" aria-label="Employee records">
        <button type="button" role="tab" aria-selected={registerSection === 'active'} className={registerSection === 'active' ? 'active' : ''} onClick={() => { setPage(1); setRegisterSection('active') }}>Active employees</button>
        <button type="button" role="tab" aria-selected={registerSection === 'archived'} className={registerSection === 'archived' ? 'active' : ''} onClick={() => { setPage(1); setRegisterSection('archived') }}>Archived employees</button>
      </div>
      <div className="toolbar"><div><strong>{total.toLocaleString()} {registerSection === 'archived' ? 'archived ' : ''}employees</strong>{registerSection === 'active' && <span className="toolbar-sub"> · Employee IDs are assigned automatically</span>}</div><div className="toolbar-controls">
        {registerSection === 'active' && <>
          <label className="permit-status-filter"><span>Permit Status</span><select value={statusFilter} onChange={event => { setPage(1); setStatusFilter(event.target.value as typeof statusFilter); setExpiryRange('all') }} aria-label="Permit Status"><option value="all">All</option><option value="active">Active</option><option value="expired">Expired</option></select></label>
          <label className="permit-status-filter"><span>Expiry Range</span><select value={expiryRange} onChange={event => { setPage(1); setExpiryRange(event.target.value as typeof expiryRange); setStatusFilter('all') }} aria-label="Expiry Range"><option value="all">All ranges</option><option value="Days1To14">1–14 Days</option><option value="Days15To30">15–30 Days</option><option value="Days31To60">31–60 Days</option></select></label>
        </>}
        <label className="search-box"><span>⌕</span><input value={search} onChange={event => setSearch(event.target.value)} placeholder={registerSection === 'archived' ? 'Search archived employees…' : 'Search employees…'} aria-label={registerSection === 'archived' ? 'Search archived employees' : 'Search employees'} /><kbd>⌘ K</kbd></label>
      </div></div>
      {loading ? <Loading /> : registerSection === 'active'
        ? employees.length
          ? <EmployeeTable employees={employees} onEdit={employee => setDialog(employee)} onArchive={archiveEmployee} archivingId={archivingId} />
          : <EmptyState title="No employees found" description={statusFilter !== 'all' ? `No ${statusFilter} employees match${query ? ' your search.' : '.'}` : query ? 'Try another search term.' : 'Add an employee to begin building the register.'} action={!query && statusFilter === 'all' && <button className="button button-primary" onClick={() => setDialog('create')}>Add employee</button>} />
        : archivedEmployees.length
          ? <ArchivedEmployeeTable employees={archivedEmployees} onUnarchive={unarchiveEmployee} unarchivingId={unarchivingId} />
          : <EmptyState title="No archived employees" description={query ? 'Try another search term.' : 'Archived employee records will appear here.'} />}
      <div className="table-footer"><span>{paginationSummary}</span><div className="pagination"><button aria-label="Previous page" disabled={page <= 1 || loading} onClick={() => setPage(page - 1)}>←</button><span>Page <strong>{page}</strong> of {pageCount}</span><button aria-label="Next page" disabled={page >= pageCount || loading} onClick={() => setPage(page + 1)}>→</button></div></div>
    </section>
    {dialog && <EmployeeDialog employee={dialog === 'create' ? null : dialog} saving={saving} onClose={() => setDialog(null)} onSave={saveEmployee} />}
  </>
}

function EmployeeTable({ employees, onEdit, onArchive, archivingId = null }: { employees: Employee[]; onEdit?: (employee: Employee) => void; onArchive?: (employee: Employee) => void; archivingId?: string | null }) {
  const hasActions = onEdit || onArchive
  return <div className="table-scroll"><table className="data-table"><thead><tr><th>EMPLOYEE</th><th>PERMIT TYPE</th><th>EXPIRY DATE</th><th>SUBSIDIARY</th><th>RENEWAL</th><th>STATUS</th>{hasActions && <th>ACTIONS</th>}</tr></thead><tbody>
    {employees.map(employee => <tr key={employee.id}>
      <td><div className="employee-cell"><span className="avatar avatar-small">{initials(employee.fullName)}</span><span><strong>{employee.fullName}</strong><small>{employee.employeeId}</small></span></div></td>
      <td>{label(employee.permitType)}</td>
      <td>{employee.permitExpiryDate ? formatDate(employee.permitExpiryDate) : <span className="muted">Not set</span>}</td>
      <td>{label(employee.subsidiary)}</td>
      <td><span className={`renewal renewal-${employee.renewalDecision?.toLowerCase() ?? 'pending'}`}>{label(employee.renewalDecision)}</span></td>
      <td><StatusBadge status={employee.permitStatus} /></td>
      {hasActions && <td><div className="employee-row-actions">
        {onEdit && <button className="button button-secondary button-small" onClick={() => onEdit(employee)}>Edit</button>}
        {onArchive && <button className="button button-secondary button-small archive-action" onClick={() => void onArchive(employee)} disabled={archivingId !== null} aria-label={`Archive ${employee.fullName}`}>{archivingId === employee.id ? 'Archiving…' : 'Archive'}</button>}
      </div></td>}
    </tr>)}
  </tbody></table></div>
}

function ArchivedEmployeeTable({ employees, onUnarchive, unarchivingId }: { employees: ArchivedEmployee[]; onUnarchive: (employee: ArchivedEmployee) => void; unarchivingId: string | null }) {
  return <div className="table-scroll"><table className="data-table"><thead><tr><th>EMPLOYEE</th><th>PERMIT TYPE</th><th>EXPIRY DATE</th><th>SUBSIDIARY</th><th>STATUS</th><th>ARCHIVED AT</th><th>ARCHIVED BY</th><th /></tr></thead><tbody>
    {employees.map(employee => <tr key={employee.id}>
      <td><div className="employee-cell"><span className="avatar avatar-small">{initials(employee.fullName)}</span><span><strong>{employee.fullName}</strong><small>{employee.employeeId}</small></span></div></td>
      <td>{label(employee.permitType)}</td>
      <td>{employee.permitExpiryDate ? formatDate(employee.permitExpiryDate) : <span className="muted">Not set</span>}</td>
      <td>{label(employee.subsidiary)}</td>
      <td><StatusBadge status={employee.permitStatus} /></td>
      <td>{formatDateTime(employee.archivedAt)}</td>
      <td>{employee.archivedByName}</td>
      <td><button className="button button-secondary button-small" onClick={() => onUnarchive(employee)} disabled={unarchivingId !== null}>{unarchivingId === employee.id ? 'Restoring…' : 'Unarchive'}</button></td>
    </tr>)}
  </tbody></table></div>
}

function EmployeeDialog({ employee, saving, onClose, onSave }: { employee: Employee | null; saving: boolean; onClose: () => void; onSave: (value: EmployeeFormValue) => void }) {
  const [fullName, setFullName] = useState(employee?.fullName ?? '')
  const [sex, setSex] = useState<Sex>(employee?.sex ?? 'Female')
  const [permitType, setPermitType] = useState(employee?.permitType ?? permitTypes[0])
  const [permitExpiryDate, setPermitExpiryDate] = useState(employee?.permitExpiryDate ?? '')
  const [subsidiary, setSubsidiary] = useState<Subsidiary>(employee?.subsidiary ?? subsidiaries[0])
  const [renewalDecision, setRenewalDecision] = useState<RenewalDecision>(employee?.renewalDecision ?? 'Pending')
  const [qualifications, setQualifications] = useState(employee?.qualifications ?? '')

  const submit = (event: FormEvent) => {
    event.preventDefault()
    onSave({ fullName: fullName.trim(), sex, permitType, permitExpiryDate: permitExpiryDate || null, subsidiary, qualifications: qualifications.trim() || null, renewalDecision })
  }

  return <div className="modal-backdrop" onMouseDown={event => { if (event.target === event.currentTarget) onClose() }}><section className="modal employee-modal" role="dialog" aria-modal="true" aria-labelledby="employee-form-title">
    <div className="modal-header"><div><div className="eyebrow">EMPLOYEE RECORD</div><h2 id="employee-form-title">{employee ? 'Update employee' : 'Add employee'}</h2><p>{employee ? `Record ${employee.employeeId}` : 'Enter employee details. The employee ID is generated automatically.'}</p></div><button className="close-button" onClick={onClose} aria-label="Close">×</button></div>
    <form onSubmit={submit} className="modal-body">
      <label className="field-full">Full name<input value={fullName} onChange={event => setFullName(event.target.value)} required maxLength={200} placeholder="Employee full name" /></label>
      <div className="field-grid"><label>Sex<select value={sex} onChange={event => setSex(event.target.value as Sex)}><option>Female</option><option>Male</option></select></label><label>Permit type<select value={permitType} onChange={event => setPermitType(event.target.value as typeof permitType)}>{permitTypes.map(value => <option key={value} value={value}>{label(value)}</option>)}</select></label></div>
      <div className="field-grid"><label>Permit expiry date<input type="date" value={permitExpiryDate} onChange={event => setPermitExpiryDate(event.target.value)} /></label><label>Subsidiary<select value={subsidiary} onChange={event => setSubsidiary(event.target.value as Subsidiary)}>{subsidiaries.map(value => <option key={value} value={value}>{label(value)}</option>)}</select></label></div>
      <label>Renewal decision<select value={renewalDecision} onChange={event => setRenewalDecision(event.target.value as RenewalDecision)}>{renewalDecisions.map(value => <option key={value} value={value}>{label(value)}</option>)}</select></label>
      <label>Qualifications <span className="optional-label">OPTIONAL</span><textarea rows={3} value={qualifications} onChange={event => setQualifications(event.target.value)} placeholder="Add relevant qualifications or notes" /></label>
      <div className="modal-footer"><button type="button" className="button button-secondary" onClick={onClose}>Cancel</button><button className="button button-primary" disabled={saving}>{saving ? 'Saving…' : employee ? 'Save changes' : 'Create employee'}</button></div>
    </form>
  </section></div>
}

type EmployeeFormValue = Pick<Employee, 'fullName' | 'sex' | 'permitType' | 'permitExpiryDate' | 'subsidiary' | 'qualifications' | 'renewalDecision'>

function SheetPage({ isAdmin, notify }: { isAdmin: boolean; notify: (text: string, tone?: ToastMessage['tone']) => void }) {
  const [proposals, setProposals] = useState<Proposal[]>([])
  const [preview, setPreview] = useState<SyncPreview | null>(null)
  const [importPreview, setImportPreview] = useState<ImportPreview | null>(null)
  const [loading, setLoading] = useState(true)
  const [checking, setChecking] = useState(false)
  const [previewingImport, setPreviewingImport] = useState(false)
  const [applyingImport, setApplyingImport] = useState(false)
  const [bulkApproving, setBulkApproving] = useState(false)
  const [resolving, setResolving] = useState<string | null>(null)
  const [employeeIds, setEmployeeIds] = useState<Record<string, string>>({})

  const loadProposals = useCallback(async () => {
    try { setProposals(await apiRequest<Proposal[]>('/employee-sheet-sync/proposals')) }
    catch (error) { notify(errorText(error), 'error') }
    finally { setLoading(false) }
  }, [notify])
  useEffect(() => { void loadProposals() }, [loadProposals])

  const checkSheet = async () => {
    setChecking(true)
    try {
      const result = await apiRequest<SyncPreview>('/employee-sheet-sync/check-now', { method: 'POST' })
      setPreview(result)
      await loadProposals()
      notify('Google Sheet check completed.')
    } catch (error) { notify(errorText(error), 'error') }
    finally { setChecking(false) }
  }

  const previewImport = async () => {
    setPreviewingImport(true)
    try {
      const result = await apiRequest<ImportPreview>('/employee-sheet-import/preview')
      setImportPreview(result)
      notify('Import preview is ready. Review the eligible rows before applying them.')
    } catch (error) { notify(errorText(error), 'error') }
    finally { setPreviewingImport(false) }
  }

  const applyImport = async () => {
    if (!importPreview) return
    setApplyingImport(true)
    try {
      const result = await apiRequest<ImportResult>('/employee-sheet-import/apply', {
        method: 'POST',
        body: JSON.stringify({ snapshotHash: importPreview.snapshotHash, rowNumbers: [], applyAllRows: true }),
      })
      notify(`Import finished: ${result.createdCount} created, ${result.linkedExistingCount} linked, ${result.failedCount} failed.`)
      setImportPreview(null)
    } catch (error) { notify(errorText(error), 'error') }
    finally { setApplyingImport(false) }
  }

  const review = async (proposal: Proposal, action: 'approve' | 'reject') => {
    try {
      await apiRequest(`/employee-sheet-sync/proposals/${proposal.id}/${action}`, { method: 'POST', body: JSON.stringify({ reviewNote: null }) })
      notify(action === 'approve' ? 'Change approved and applied.' : 'Change rejected.')
      await loadProposals()
    } catch (error) { notify(errorText(error), 'error') }
  }

  const eligibleBulkProposals = proposals.filter(proposal =>
    proposal.status === 'PendingReview' &&
    proposal.type !== 'UnmatchedEmployee' &&
    proposal.type !== 'MissingEmployee')

  const approveAll = async () => {
    if (!isAdmin || bulkApproving || eligibleBulkProposals.length === 0) return
    const confirmed = window.confirm(
      `Approve all ${eligibleBulkProposals.length} eligible proposals? This may create or update employee records. Missing, unmatched, and proposals requiring further review are excluded.`,
    )
    if (!confirmed) return

    setBulkApproving(true)
    try {
      const result = await apiRequest<BulkProposalReviewResult>('/employee-sheet-sync/proposals/bulk-review', {
        method: 'POST',
        body: JSON.stringify({
          proposalIds: eligibleBulkProposals.map(proposal => proposal.id),
          approve: true,
          reviewNote: null,
        }),
      })
      await loadProposals()
      if (result.failedCount === 0) {
        notify(`${result.succeededCount} proposals approved.`)
      } else {
        const messages = result.rows
          .filter(row => !row.isSuccess)
          .flatMap(row => row.errors)
          .map(message => message.trim())
          .filter(Boolean)
          .slice(0, 2)
        const details = messages.length > 0 ? ` ${messages.join(' ')}` : ''
        notify(
          `Bulk approval completed: ${result.succeededCount} succeeded, ${result.failedCount} failed.${details}`,
          'error',
        )
      }
    } catch (error) {
      notify(errorText(error), 'error')
      await loadProposals()
    } finally {
      setBulkApproving(false)
    }
  }

  const resolveProposal = async (proposal: Proposal) => {
    const employeeId = employeeIds[proposal.id]?.trim()
    if (!employeeId) { notify('Enter the correct employee ID first.', 'error'); return }
    setResolving(proposal.id)
    try {
      await apiRequest(`/employee-sheet-sync/proposals/${proposal.id}/resolve`, { method: 'POST', body: JSON.stringify({ employeeId }) })
      notify('Employee ID linked to the sheet row.')
      setEmployeeIds(current => ({ ...current, [proposal.id]: '' }))
      await loadProposals()
    } catch (error) { notify(errorText(error), 'error') }
    finally { setResolving(null) }
  }

  const pending = proposals.filter(item => ['PendingReview', 'NeedsReview'].includes(item.status))
  return <>
    <PageHeading eyebrow="GOOGLE SHEETS" title="Sheet changes" description="Import new records, then review proposed changes to existing employees." action={<><button className="button button-secondary" onClick={previewImport} disabled={previewingImport}>{previewingImport ? 'Preparing preview…' : '＋ Preview new records'}</button><button className="button button-primary" onClick={checkSheet} disabled={checking}><span className={checking ? 'spin' : ''}>↻</span>{checking ? 'Checking sheet…' : 'Check for changes'}</button></>} />
    {importPreview && <ImportPreviewPanel preview={importPreview} applying={applyingImport} onApply={applyImport} onClose={() => setImportPreview(null)} />}
    <div className="sheet-summary-grid">
      <div className="surface sheet-summary"><span className="sync-icon">↔</span><div><small>SYNC STATUS</small><strong>Manual check available</strong><p>Sheet changes are proposed first. Approved changes are then applied to employee records.</p></div></div>
      <div className="surface sheet-count"><span className="count-label">Awaiting review</span><strong>{loading ? '—' : pending.length}</strong><span className="count-sub">{isAdmin ? 'Ready for your decision' : 'An Admin HR must approve these'}</span></div>
      {preview && <div className="surface sheet-count"><span className="count-label">Last check · rows</span><strong>{preview.dataRowCount}</strong><span className="count-sub">{preview.modifiedCount} modified · {preview.unmatchedCount} unmatched</span></div>}
    </div>
    {preview && <div className="preview-ribbon"><span>✓</span><div><strong>Latest sheet check finished</strong><small>{preview.createdProposalCount} proposals created, {preview.flaggedForReviewCount} flagged for review · {preview.unchangedCount} unchanged rows</small></div></div>}
    <section className="surface proposals-panel"><div className="panel-heading"><div><h2>Change proposals</h2><p>Review detected changes before they update employee records.</p></div><div className="proposal-heading-actions"><span className="count-pill">{pending.length} pending</span>{isAdmin && <button className="button button-primary button-small" onClick={() => void approveAll()} disabled={bulkApproving || loading || eligibleBulkProposals.length === 0}>{bulkApproving ? 'Approving…' : `Approve All (${eligibleBulkProposals.length})`}</button>}</div></div>
      {loading ? <Loading /> : proposals.length === 0 ? <EmptyState title="No sheet proposals yet" description="Run a check to compare the connected Google Sheet with employee records." action={<button className="button button-secondary" onClick={checkSheet}>Check sheet</button>} /> : <div className="proposal-list">{proposals.map(proposal => <ProposalCard key={proposal.id} proposal={proposal} isAdmin={isAdmin} employeeId={employeeIds[proposal.id] ?? ''} onEmployeeId={value => setEmployeeIds(current => ({ ...current, [proposal.id]: value }))} onReview={action => void review(proposal, action)} onResolve={() => void resolveProposal(proposal)} resolving={resolving === proposal.id} />)}</div>}
    </section>
  </>
}

function ImportPreviewPanel({ preview, applying, onApply, onClose }: { preview: ImportPreview; applying: boolean; onApply: () => void; onClose: () => void }) {
  const eligible = preview.rows.filter(row => ['ReadyToCreate', 'PossibleExistingEmployee'].includes(row.status))
  return <section className="surface import-panel"><div className="panel-heading"><div><h2>Initial import preview</h2><p>Rows are revalidated against the sheet before being applied.</p></div><button className="close-button" onClick={onClose} aria-label="Close import preview">×</button></div>
    <div className="import-metrics"><span><strong>{preview.readyToCreateCount}</strong> ready to create</span><span><strong>{preview.possibleExistingEmployeeCount}</strong> possible matches</span><span><strong>{preview.invalidCount}</strong> invalid</span><span><strong>{preview.duplicateCount}</strong> duplicates</span></div>
    <div className="table-scroll"><table className="data-table"><thead><tr><th>ROW</th><th>EMPLOYEE</th><th>EMPLOYEE ID</th><th>EXPIRY</th><th>STATUS</th><th>NOTES</th></tr></thead><tbody>{preview.rows.map(row => <tr key={row.rowNumber}><td>{row.rowNumber}</td><td>{row.fullName || '—'}</td><td>{row.employeeId || row.candidateEmployeeId || '—'}</td><td>{row.permitExpiryDate ? formatDate(row.permitExpiryDate) : '—'}</td><td><StatusBadge status={row.status} /></td><td>{row.errors.join('; ') || '—'}</td></tr>)}</tbody></table></div>
    <div className="import-footer"><span>{eligible.length} eligible rows will be applied using the preview snapshot.</span><button className="button button-primary" disabled={applying || eligible.length === 0} onClick={onApply}>{applying ? 'Applying…' : `Apply ${eligible.length} eligible rows`}</button></div>
  </section>
}

function ProposalCard({ proposal, isAdmin, employeeId, onEmployeeId, onReview, onResolve, resolving }: { proposal: Proposal; isAdmin: boolean; employeeId: string; onEmployeeId: (value: string) => void; onReview: (action: 'approve' | 'reject') => void; onResolve: () => void; resolving: boolean }) {
  const details = proposal.latestProposedValuesJson || proposal.proposedValuesJson
  const parsed = details ? (() => { try { return JSON.stringify(JSON.parse(details), null, 2) } catch { return details } })() : 'No proposed values'
  const pending = ['PendingReview', 'NeedsReview'].includes(proposal.status)
  const unmatched = proposal.type === 'UnmatchedEmployee'
  return <article className="proposal-card"><div className="proposal-main"><span className={`proposal-type type-${proposal.type.toLowerCase()}`}>{label(proposal.type)}</span><span className="proposal-id">{proposal.employeeId || 'ID not matched'}{proposal.sheetRowNumber ? ` · Sheet row ${proposal.sheetRowNumber}` : ''}</span><StatusBadge status={proposal.status} /><span className="proposal-date">{formatDateTime(proposal.detectedAt)}</span></div>
    <details className="proposal-details"><summary>View proposed record changes</summary><pre>{parsed}</pre></details>
    {unmatched && <div className="resolve-row"><span>Link this sheet row to the correct employee record:</span><input aria-label="Correct employee ID" placeholder="e.g. HGL1042" value={employeeId} onChange={event => onEmployeeId(event.target.value)} /><button className="button button-secondary button-small" onClick={onResolve} disabled={resolving}>{resolving ? 'Linking…' : 'Link employee'}</button></div>}
    {pending && isAdmin && <div className="proposal-actions"><span>As Admin HR, you can certify this change.</span><div><button className="button button-secondary button-small" onClick={() => onReview('reject')}>Reject</button><button className="button button-primary button-small" onClick={() => onReview('approve')}>Approve & apply</button></div></div>}
    {pending && !isAdmin && <div className="review-notice"><span>ⓘ</span>Only an Admin HR can approve or reject this proposal.</div>}
  </article>
}

function NotificationsPage({ isAdmin, unread, notify, onUnreadChange }: { isAdmin: boolean; unread: number; notify: (text: string, tone?: ToastMessage['tone']) => void; onUnreadChange: (count: number) => void }) {
  const [items, setItems] = useState<Notification[]>([])
  const [filter, setFilter] = useState<'all' | 'unread'>('all')
  const [loading, setLoading] = useState(true)
  const [scanning, setScanning] = useState(false)
  const [scanResult, setScanResult] = useState<ReminderScanResult | null>(null)
  const requestId = useRef(0)
  const load = useCallback(async () => {
    const currentRequestId = ++requestId.current
    setLoading(true)
    try {
      const [list, count] = await Promise.all([
        apiRequest<Notification[]>(`/notifications?count=100${filter === 'unread' ? '&isRead=false' : ''}`),
        apiRequest<number>('/notifications/unread-count'),
      ])
      if (currentRequestId !== requestId.current) return
      setItems(list)
      onUnreadChange(count)
    } catch (error) {
      if (currentRequestId === requestId.current) notify(errorText(error), 'error')
    } finally {
      if (currentRequestId === requestId.current) setLoading(false)
    }
  }, [filter, notify, onUnreadChange])
  useEffect(() => {
    void load()
    return () => { requestId.current += 1 }
  }, [load])

  const setRead = async (item: Notification, read: boolean) => {
    try {
      await apiRequest(`/notifications/${item.id}/${read ? 'read' : 'unread'}`, { method: 'PATCH' })
      await load()
      notify(read ? 'Notification marked as read.' : 'Notification marked unread.')
    } catch (error) { notify(errorText(error), 'error') }
  }

  const markAll = async () => {
    try { await apiRequest('/notifications/mark-all-read', { method: 'POST' }); await load(); notify('All notifications marked as read.') }
    catch (error) { notify(errorText(error), 'error') }
  }

  const runScan = async () => {
    setScanning(true)
    setScanResult(null)
    try {
      const result = await apiRequest<ReminderScanResult>('/notifications/visa-expiry/scan-now', { method: 'POST' })
      setScanResult(result)
      await load()
      notify(`Scan complete: ${result.employeesMatched} matching employees; ${result.emailsSent} email digests sent.`)
    } catch (error) { notify(errorText(error), 'error') }
    finally { setScanning(false) }
  }

  return <>
    <PageHeading eyebrow="INBOX" title="Notifications" description="System alerts and upcoming permit reminders for your account." action={<>{isAdmin && <button className="button button-primary" onClick={() => void runScan()} disabled={scanning}>{scanning ? 'Scanning…' : 'Run reminder scan now'}</button>}<button className="button button-secondary" onClick={markAll} disabled={loading || unread === 0}>Mark all read</button></>} />
    {scanResult && <div className="access-info surface"><div className="access-info-icon">✓</div><p><strong>Scan completed for {scanResult.processingDateUtc}</strong><br />{scanResult.employeesMatched} employees matched the 60, 30 or 14 day windows or had already expired · {scanResult.notificationsCreated} new in-app alerts · {scanResult.emailAttempts} email attempts · {scanResult.emailsSent} sent · {scanResult.emailFailures} failed. Previously sent email notifications were skipped.</p></div>}
    <section className="surface notifications-panel"><div className="filter-tabs"><button className={filter === 'all' ? 'active' : ''} onClick={() => setFilter('all')}>All notifications</button><button className={filter === 'unread' ? 'active' : ''} onClick={() => setFilter('unread')}>Unread</button></div>
      {loading ? <Loading /> : items.length === 0 ? <EmptyState title={filter === 'unread' ? 'You’re all caught up' : 'No notifications yet'} description={filter === 'unread' ? 'New alerts will show here when they need your attention.' : 'System alerts and permit reminders will appear here.'} /> : <div className="notification-list">{items.map(item => <article className={`notification-item ${item.readAt ? 'read' : 'unread'}`} key={item.id}><span className={`notification-type-icon ${item.type === 'SyncFailure' ? 'notify-danger' : 'notify-calendar'}`}>{item.type === 'SyncFailure' ? '!' : '◷'}</span><div className="notification-body"><div className="notification-title-row"><strong>{item.title}</strong>{!item.readAt && <span className="unread-dot" />}</div><p>{item.message}</p><small>{formatDateTime(item.createdAt)}</small></div><button className="text-button notification-toggle" onClick={() => void setRead(item, !item.readAt)}>{item.readAt ? 'Mark unread' : 'Mark read'}</button></article>)}</div>}
    </section>
  </>
}

function AuditPage({ notify }: { notify: (text: string, tone?: ToastMessage['tone']) => void }) {
  const [page, setPage] = useState(1)
  const [employeeId, setEmployeeId] = useState('')
  const [query, setQuery] = useState('')
  const [result, setResult] = useState<Page<AuditLog> | null>(null)
  const [loading, setLoading] = useState(true)
  const requestSequence = useRef(0)

  const load = useCallback(async () => {
    const requestId = ++requestSequence.current
    setLoading(true)
    try {
      const params = new URLSearchParams({ page: String(page), pageSize: '25' })
      if (query.trim()) params.set('employeeId', query.trim())
      const nextResult = await apiRequest<Page<AuditLog>>(`/audit-logs?${params.toString()}`)
      if (requestId === requestSequence.current) setResult(nextResult)
    } catch (error) { if (requestId === requestSequence.current) notify(errorText(error), 'error') }
    finally { if (requestId === requestSequence.current) setLoading(false) }
  }, [page, query, notify])
  useEffect(() => { void load() }, [load])
  useEffect(() => {
    if (!result) return
    if (result.totalPages === 0 && page !== 1) setPage(1)
    else if (result.totalPages > 0 && page > result.totalPages) setPage(result.totalPages)
  }, [page, result])

  return <>
    <PageHeading eyebrow="RECORD HISTORY" title="Audit history" description="Review employee and sheet changes recorded by the system." />
    <section className="surface users-panel audit-panel">
      <div className="toolbar">
        <div><strong>{result?.totalCount ?? 0} recorded operations</strong><span className="toolbar-sub"> · New changes appear at the top</span></div>
        <form className="search-box" onSubmit={event => { event.preventDefault(); setPage(1); setQuery(employeeId.trim()) }}>
          <span>⌕</span><input value={employeeId} onChange={event => setEmployeeId(event.target.value)} placeholder="Filter by employee ID" aria-label="Filter by employee ID" />
          <button className="text-button" type="submit">Search</button>
        </form>
      </div>
      {loading ? <Loading /> : !result?.data.length ? <EmptyState title="No audit entries found" description={query ? 'No matching history for that employee ID.' : 'Employee edits and sheet decisions will appear here.'} /> : <div className="audit-list">{result.data.map(item => <article className="audit-item" key={item.id}>
        <div className="audit-heading"><span className="role-pill role-hr">{label(item.action)}</span><strong>{item.entityType === 'Employee' ? `Employee ${item.entityId}` : `${label(item.entityType)} ${item.entityId}`}</strong><time>{formatDateTime(item.performedAt)}</time></div>
        <div className="audit-meta">By {item.performedByName} <span>·</span> {item.performedByUserId}</div>
        {item.changes && <details className="proposal-details"><summary>View changed fields</summary><AuditChanges value={item.changes} /></details>}
      </article>)}</div>}
      {result && result.totalPages > 0 && <nav className="audit-pagination" aria-label="Audit history pages">
        <button className="button button-secondary audit-page-button" disabled={result.page <= 1 || loading} onClick={() => setPage(current => Math.max(1, current - 1))}>Previous</button>
        <p className="audit-page-indicator" aria-live="polite">Page <strong>{result.page}</strong> <span>of</span> <strong>{result.totalPages}</strong></p>
        <button className="button button-secondary audit-page-button" disabled={result.page >= result.totalPages || loading} onClick={() => setPage(current => Math.min(result.totalPages, current + 1))}>Next</button>
      </nav>}
    </section>
  </>
}

function AuditChanges({ value }: { value: string }) {
  try {
    const parsed = JSON.parse(value) as Record<string, unknown>
    const beforeKey = Object.keys(parsed).find(key => key.toLowerCase() === 'before')
    const afterKey = Object.keys(parsed).find(key => key.toLowerCase() === 'after')
    const before = beforeKey ? parsed[beforeKey] as Record<string, unknown> : null
    const after = afterKey ? parsed[afterKey] as Record<string, unknown> : null
    if (before && after) {
      const fields = [...new Set([...Object.keys(before), ...Object.keys(after)])]
        .filter(key => JSON.stringify(before[key]) !== JSON.stringify(after[key]))
      return fields.length ? <div className="table-scroll"><table className="data-table"><thead><tr><th>FIELD</th><th>BEFORE</th><th>AFTER</th></tr></thead><tbody>{fields.map(field => <tr key={field}><td>{auditFieldLabel(field)}</td><td>{auditValue(before[field])}</td><td>{auditValue(after[field])}</td></tr>)}</tbody></table></div> : <p className="audit-no-diff">No field differences were recorded.</p>
    }
    return <pre>{JSON.stringify(parsed, null, 2)}</pre>
  } catch { return <pre>{value}</pre> }
}

function auditFieldLabel(field: string): string {
  return label(field.replace(/UserId$/i, ''))
}

function auditValue(value: unknown): string {
  if (value === undefined) return '—'
  if (value === null) return 'null'
  if (typeof value === 'string') return value || '—'
  return JSON.stringify(value)
}

function UsersPage({ user, notify }: { user: User; notify: (text: string, tone?: ToastMessage['tone']) => void }) {
  const [users, setUsers] = useState<User[]>([])
  const [loading, setLoading] = useState(true)
  const [updating, setUpdating] = useState<string | null>(null)
  const [search, setSearch] = useState('')
  const load = useCallback(async () => {
    setLoading(true)
    try { setUsers(await apiRequest<User[]>('/admin/users')) }
    catch (error) { notify(errorText(error), 'error') }
    finally { setLoading(false) }
  }, [notify])
  useEffect(() => { void load() }, [load])

  const setRole = async (target: User, role: 'HR' | 'Admin HR') => {
    const action = target.isApproved
      ? `Change ${target.fullName} to ${role}? They will need to sign in again.`
      : `Approve ${target.fullName} and grant HR access?`
    if (!window.confirm(action)) return
    setUpdating(target.id)
    try {
      await apiRequest(`/admin/users/${encodeURIComponent(target.id)}/role`, { method: 'PUT', body: JSON.stringify({ role }) })
      notify(target.isApproved
        ? `${target.fullName} is now ${role}.`
        : `${target.fullName} is approved and now has HR access.`)
      await load()
    } catch (error) { notify(errorText(error), 'error') }
    finally { setUpdating(null) }
  }
  const setAccountActive = async (target: User, activate: boolean) => {
    const action = activate
      ? `Reactivate ${target.fullName}?`
      : `Deactivate ${target.fullName}? Their current sessions will be ended.`
    if (!window.confirm(action)) return
    setUpdating(target.id)
    try {
      await apiRequest(`/admin/users/${encodeURIComponent(target.id)}/status`, {
        method: 'PUT',
        body: JSON.stringify({ isActive: activate }),
      })
      notify(`${target.fullName}'s account was ${activate ? 'reactivated' : 'deactivated'}.`)
      await load()
    } catch (error) { notify(errorText(error), 'error') }
    finally { setUpdating(null) }
  }
  const filtered = users.filter(item => `${item.fullName} ${item.email}`.toLowerCase().includes(search.toLowerCase()))

  return <>
    <PageHeading eyebrow="ACCESS CONTROL" title="User access" description="Manage HR access to employee records and change approvals." action={<span className="primary-admin-callout"><span>✦</span> Your role: {user.isPrimaryAdminHr ? 'Primary Admin HR' : 'Admin HR'}</span>} />
    <div className="access-info surface"><div className="access-info-icon">i</div><p><strong>Admin HR approval rights</strong><br />Only Admin HR can approve or reject incoming sheet changes. Only the primary Admin HR can demote another Admin HR.</p></div>
    <section className="surface users-panel"><div className="toolbar"><div><strong>{users.length} system users</strong><span className="toolbar-sub"> · Roles are applied to the next authenticated session</span></div><label className="search-box"><span>⌕</span><input value={search} onChange={event => setSearch(event.target.value)} placeholder="Search users…" aria-label="Search users" /></label></div>
      {loading ? <Loading /> : filtered.length === 0 ? <EmptyState title="No users found" description={search ? 'Try another name or email.' : 'User accounts will appear here after registration.'} /> : <div className="table-scroll"><table className="data-table user-table"><thead><tr><th>USER</th><th>ROLE</th><th>ACCOUNT CREATED</th><th>ACCESS</th><th /></tr></thead><tbody>{filtered.map(target => {
        const targetIsAdmin = target.roles.includes('Admin HR')
        const targetIsHr = target.roles.includes('HR')
        const isSelf = user.id === target.id
        const isPrimaryTarget = target.isPrimaryAdminHr
        const cannotDemote = targetIsAdmin && (!user.isPrimaryAdminHr || isPrimaryTarget || isSelf)
        return <tr key={target.id}><td><div className="employee-cell"><span className="avatar avatar-small">{target.initials || initials(target.fullName)}</span><span><strong>{target.fullName}</strong><small>{target.email}</small></span></div></td>
          <td>{target.isApproved ? <span className={`role-pill ${targetIsAdmin ? 'role-admin' : 'role-hr'}`}>{targetIsAdmin ? 'Admin HR' : targetIsHr ? 'HR' : 'No role'}{isPrimaryTarget && <span className="primary-star"> · Primary</span>}</span> : <StatusBadge status="Pending approval" />}</td>
          <td>{formatDate(target.createdAt)}</td><td><StatusBadge status={!target.isApproved ? 'Pending' : target.isActive ? 'Active' : 'Inactive'} /></td>
          <td>{<>
            {!target.isApproved
              ? <button className="button button-secondary button-small" disabled={updating === target.id} onClick={() => void setRole(target, 'HR')}>{updating === target.id ? 'Saving…' : 'Approve & grant HR'}</button>
              : targetIsAdmin
                ? <button className="button button-secondary button-small" disabled={updating === target.id || cannotDemote} title={isPrimaryTarget ? 'The primary Admin HR cannot be demoted.' : !user.isPrimaryAdminHr ? 'Only the primary Admin HR can demote another Admin HR.' : isSelf ? 'You cannot demote your own account.' : ''} onClick={() => void setRole(target, 'HR')}>{updating === target.id ? 'Saving…' : 'Set as HR'}</button>
                : <button className="button button-secondary button-small" disabled={updating === target.id} onClick={() => void setRole(target, 'Admin HR')}>{updating === target.id ? 'Saving…' : 'Promote to Admin HR'}</button>}
            {target.isApproved && target.isActive && !isSelf && !isPrimaryTarget && <button className="button button-secondary button-small" disabled={updating === target.id} onClick={() => void setAccountActive(target, false)} style={{ marginLeft: '0.5rem' }}>Deactivate</button>}
            {target.isApproved && !target.isActive && <button className="button button-secondary button-small" disabled={updating === target.id} onClick={() => void setAccountActive(target, true)} style={{ marginLeft: '0.5rem' }}>Reactivate</button>}
          </>}</td>
        </tr>
      })}</tbody></table></div>}
    </section>
  </>
}

function StatusBadge({ status }: { status: string }) {
  const key = status.toLowerCase()
  const tone = ['active', 'approved', 'resolved', 'renew'].includes(key) ? 'good' : ['expired', 'rejected', 'invalid', 'inactive'].includes(key) ? 'bad' : ['notset', 'pendingreview', 'needsreview', 'pending', 'pending approval', 'unmatched'].includes(key) ? 'warning' : 'neutral'
  return <span className={`status-badge status-${tone}`}><i />{label(status)}</span>
}

function Toast({ toast }: { toast: ToastMessage | null }) {
  if (!toast) return null
  return <div className={`toast toast-${toast.tone}`} role="status"><span>{toast.tone === 'success' ? '✓' : '!'}</span>{toast.text}</div>
}

function EmptyState({ title, description, action }: { title: string; description: string; action?: ReactNode }) {
  return <div className="empty-state"><span className="empty-mark">⌁</span><strong>{title}</strong><p>{description}</p>{action && <div className="empty-action">{action}</div>}</div>
}

function Loading() { return <div className="loading-state"><span className="spinner" />Loading data…</div> }
function initials(name: string) { return name.split(/\s+/).filter(Boolean).slice(0, 2).map(part => part[0]).join('').toUpperCase() }
function formatDate(value: string) { return new Intl.DateTimeFormat('en-ZA', { day: '2-digit', month: 'short', year: 'numeric' }).format(new Date(`${value.slice(0, 10)}T00:00:00`)) }
function formatDateTime(value: string) { return new Intl.DateTimeFormat('en-ZA', { day: '2-digit', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit' }).format(new Date(value)) }

export default App
