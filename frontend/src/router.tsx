import type { ReactNode } from 'react'
import { createBrowserRouter, type RouteObject } from 'react-router'
import { RequireAuth } from './auth/RequireAuth'
import { RequireRole } from './auth/RequireRole'
import { AbsenceCalendarPage } from './features/absenceCalendar/AbsenceCalendarPage'
import { AbsencesPage } from './features/absences/AbsencesPage'
import { UsersPage } from './features/admin/UsersPage'
import { AbsenceApprovalPage } from './features/approvals/AbsenceApprovalPage'
import { ApprovalsPage } from './features/approvals/ApprovalsPage'
import { TimesheetApprovalPage } from './features/approvals/TimesheetApprovalPage'
import { HrPage } from './features/hr/HrPage'
import { EmployeeProfilePage } from './features/organization/EmployeeProfilePage'
import { OrganizationPage } from './features/organization/OrganizationPage'
import { ProjectDetailPage } from './features/projects/ProjectDetailPage'
import { ProjectsPage } from './features/projects/ProjectsPage'
import { SettlementPeriodsPage } from './features/settlementPeriods/SettlementPeriodsPage'
import { TimeTrackingPage } from './features/timeTracking/TimeTrackingPage'
import { AppLayout } from './layout/AppLayout'
import { allModules, type ModuleKey } from './layout/navigation'
import { DashboardPage } from './pages/DashboardPage'
import { LoginPage } from './pages/LoginPage'
import { ModulePlaceholderPage } from './pages/ModulePlaceholderPage'
import { NotFoundPage } from './pages/NotFoundPage'
import { RouteErrorPage } from './pages/RouteErrorPage'

/** Pages implemented so far; remaining modules render a placeholder until their milestone. */
const pages: Partial<Record<ModuleKey, ReactNode>> = {
  dashboard: <DashboardPage />,
  timeTracking: <TimeTrackingPage />,
  absences: <AbsencesPage />,
  approvals: <ApprovalsPage />,
  absenceCalendar: <AbsenceCalendarPage />,
  organization: <OrganizationPage />,
  projects: <ProjectsPage />,
  hr: <HrPage />,
  adminUsers: <UsersPage />,
  adminPeriods: <SettlementPeriodsPage />,
}

/** Pages below a module's main page; they are visible to everyone who can open the module. */
const subpageRoutes: RouteObject[] = [
  { path: 'organization/employees/:id', element: <EmployeeProfilePage /> },
  { path: 'projects/:id', element: <ProjectDetailPage /> },
  { path: 'approvals/timesheets/:id', element: <TimesheetApprovalPage /> },
  { path: 'approvals/absences/:id', element: <AbsenceApprovalPage /> },
]

const moduleRoutes: RouteObject[] = allModules.map((module) => {
  const element = (
    <RequireRole roles={module.roles}>{pages[module.key] ?? <ModulePlaceholderPage module={module} />}</RequireRole>
  )
  return module.path === '/' ? { index: true, element } : { path: module.path.slice(1), element }
})

export const router = createBrowserRouter([
  { path: '/login', element: <LoginPage />, errorElement: <RouteErrorPage /> },
  {
    element: <RequireAuth />,
    errorElement: <RouteErrorPage />,
    children: [
      {
        path: '/',
        element: <AppLayout />,
        children: [...moduleRoutes, ...subpageRoutes, { path: '*', element: <NotFoundPage /> }],
      },
    ],
  },
])
