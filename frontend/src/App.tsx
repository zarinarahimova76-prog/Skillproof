import { Navigate, Route, Routes } from "react-router-dom";
import type { ReactNode } from "react";
import type { Role } from "./api/client";
import Layout from "./components/Layout";
import { Spinner } from "./components/ui";
import { homeFor, useAuth } from "./lib/auth";
import { ConfirmEmailPage, ForgotPasswordPage, LoginPage, RegisterPage, ResetPasswordPage } from "./pages/AuthPages";
import { AccountPage, NotificationsPage } from "./pages/CommonPages";
import { ProfilePage, ProfilePreviewPage } from "./pages/ProfilePage";
import { TaskDetailPage, TasksPage } from "./pages/TasksPages";
import { AssignmentPage, MyAssignmentsPage, MyResultsPage } from "./pages/CandidateWork";
import { MyApplicationsPage, VacanciesPage, VacancyDetailPage } from "./pages/VacanciesPages";
import { EmployerPage, VacancyManagePage } from "./pages/EmployerPages";
import { CandidateDetailPage, CandidatesPage, FavoritesPage } from "./pages/CandidatesPages";
import { AssessmentPage, EvaluatorPage, TaskEditorPage } from "./pages/EvaluatorPages";
import { AdminPage } from "./pages/AdminPage";
import { LandingPage } from "./pages/Landing";
import { PrivacyPage } from "./pages/PrivacyPage";
import { DashboardPage } from "./pages/Dashboard";

function Guard({ roles, children }: { roles?: Role[]; children: ReactNode }) {
  const { user, loading, hasRole } = useAuth();
  if (loading) return <div className="grid min-h-screen place-items-center"><Spinner className="h-10 w-10" /></div>;
  if (!user) return <Navigate to="/login" replace />;
  if (roles && !hasRole(...roles)) return <Navigate to={homeFor()} replace />;
  return <>{children}</>;
}

function Home() {
  const { user, loading } = useAuth();
  if (loading) return <div className="grid min-h-screen place-items-center"><Spinner className="h-8 w-8" /></div>;
  return user ? <Navigate to={homeFor()} replace /> : <LandingPage />;
}

const g = (el: ReactNode, roles?: Role[]) => <Guard roles={roles}>{el}</Guard>;

export default function App() {
  return (
    <Routes>
      <Route path="/" element={<Home />} />
      <Route path="/login" element={<LoginPage />} />
      <Route path="/register" element={<RegisterPage />} />
      <Route path="/confirm-email" element={<ConfirmEmailPage />} />
      <Route path="/forgot-password" element={<ForgotPasswordPage />} />
      <Route path="/privacy" element={<PrivacyPage />} />
      <Route path="/reset-password" element={<ResetPasswordPage />} />

      <Route element={g(<Layout />)}>
        <Route path="/home" element={<DashboardPage />} />
        <Route path="/account" element={<AccountPage />} />
        <Route path="/notifications" element={<NotificationsPage />} />
        <Route path="/tasks" element={<TasksPage />} />
        <Route path="/tasks/:id" element={<TaskDetailPage />} />
        <Route path="/vacancies" element={<VacanciesPage />} />
        <Route path="/vacancies/:id" element={<VacancyDetailPage />} />

        <Route path="/profile" element={g(<ProfilePage />, ["Candidate"])} />
        <Route path="/profile/preview" element={g(<ProfilePreviewPage />, ["Candidate"])} />
        <Route path="/my/assignments" element={g(<MyAssignmentsPage />, ["Candidate"])} />
        <Route path="/my/assignments/:id" element={g(<AssignmentPage />, ["Candidate"])} />
        <Route path="/my/results" element={g(<MyResultsPage />, ["Candidate"])} />
        <Route path="/my/applications" element={g(<MyApplicationsPage />, ["Candidate"])} />

        <Route path="/employer" element={g(<EmployerPage />, ["Employer"])} />
        <Route path="/employer/vacancies/:id" element={g(<VacancyManagePage />, ["Employer", "Admin"])} />
        <Route path="/candidates" element={g(<CandidatesPage />, ["Employer", "Admin"])} />
        <Route path="/candidates/:id" element={g(<CandidateDetailPage />, ["Employer", "Admin"])} />
        <Route path="/favorites" element={g(<FavoritesPage />, ["Employer"])} />

        <Route path="/evaluator" element={g(<EvaluatorPage />, ["Evaluator", "Admin"])} />
        <Route path="/evaluator/tasks/new" element={g(<TaskEditorPage />, ["Evaluator", "Admin"])} />
        <Route path="/evaluator/assessments/:id" element={g(<AssessmentPage />, ["Evaluator", "Admin"])} />

        <Route path="/admin" element={g(<AdminPage />, ["Admin"])} />
        <Route path="*" element={<div className="py-20 text-center"><div className="num text-6xl text-accent">404</div><p className="mt-3 text-muted">Такой страницы нет. Возможно, ссылка устарела.</p></div>} />
      </Route>
    </Routes>
  );
}
