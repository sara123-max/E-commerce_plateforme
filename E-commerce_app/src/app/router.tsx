import { createBrowserRouter, type RouteObject } from 'react-router'
import { PlatformLayout } from '@/layouts/PlatformLayout'
import { AuthLayout } from '@/layouts/AuthLayout'
import { DashboardLayout } from '@/layouts/DashboardLayout'
import { HomePage } from '@/features/platform/pages/HomePage'
import { NotFoundPage } from '@/features/platform/pages/NotFoundPage'
import { GuestOnly, RequireAuth } from '@/features/auth/routes/guards'
import { LoginPage } from '@/features/auth/pages/LoginPage'
import { ForgotPasswordPage } from '@/features/auth/pages/ForgotPasswordPage'
import { ResetPasswordPage } from '@/features/auth/pages/ResetPasswordPage'
import { AcceptInvitationPage } from '@/features/auth/pages/AcceptInvitationPage'
import { HomepageEditorPage } from '@/features/homepage/HomepageEditorPage'
import { TeamPage } from '@/features/team/TeamPage'
import { RegistrationFlowRoute } from '@/features/auth/register/RegistrationFlowRoute'
import { RegisterAccountPage } from '@/features/auth/register/RegisterAccountPage'
import { RegisterVerifyPage } from '@/features/auth/register/RegisterVerifyPage'
import { RegisterShopPage } from '@/features/auth/register/RegisterShopPage'
import { DashboardHomePage } from '@/features/dashboard/pages/DashboardHomePage'
import { AdminLayout } from '@/layouts/AdminLayout'
import { AdminStoresPage } from '@/features/admin/pages/AdminStoresPage'
import { AdminStoreDetailPage } from '@/features/admin/pages/AdminStoreDetailPage'
import { AdminPaymentsPage } from '@/features/admin/pages/AdminPaymentsPage'
import { AdminSubscriptionsPage } from '@/features/admin/pages/AdminSubscriptionsPage'
import { AdminPlansPage } from '@/features/admin/pages/AdminPlansPage'
import { AdminAuditPage } from '@/features/admin/pages/AdminAuditPage'
import { AdminMonitoringPage } from '@/features/admin/pages/AdminMonitoringPage'
import { AdminLogsPage } from '@/features/admin/pages/AdminLogsPage'
import { CategoriesPage } from '@/features/catalogue/categories/CategoriesPage'
import { ProductsPage } from '@/features/catalogue/products/ProductsPage'
import { ProductFormPage } from '@/features/catalogue/products/ProductFormPage'
import { DeliveryMethodsPage } from '@/features/delivery/DeliveryMethodsPage'
import { DeliveryMethodFormPage } from '@/features/delivery/DeliveryMethodFormPage'
import { StockPage } from '@/features/catalogue/stock/StockPage'
import { OrdersPage } from '@/features/orders/OrdersPage'
import { OrderDetailPage } from '@/features/orders/OrderDetailPage'
import { CustomersPage } from '@/features/customers/CustomersPage'
import { CustomerDetailPage } from '@/features/customers/CustomerDetailPage'
import { CouponsPage } from '@/features/coupons/CouponsPage'
import { SubscriptionPage } from '@/features/subscription/SubscriptionPage'
import { AuditLogPage } from '@/features/audit/AuditLogPage'

/**
 * Application routes.
 * - public platform pages (PlatformLayout)
 * - authentication pages (AuthLayout): only for visitors who are not signed in,
 *   except /reset-password and /invitation, opened from an email / SMS link (they never need a session)
 * - /dashboard/*  merchant back-office (signed in, with a shop)
 * - /admin/*      platform Super Admin
 * - storefront    resolved from the shop subdomain (later phases)
 * The guards only shape the UI: the API checks the session and permissions on every request.
 */
export const routes: RouteObject[] = [
  {
    element: <AuthLayout />,
    children: [
      {
        element: <GuestOnly />,
        children: [
          { path: 'login', element: <LoginPage /> },
          { path: 'forgot-password', element: <ForgotPasswordPage /> },
          {
            // Merchant sign-up in 3 steps (state shared in memory by the parent route).
            path: 'register',
            element: <RegistrationFlowRoute />,
            children: [
              { index: true, element: <RegisterAccountPage /> },
              { path: 'verify', element: <RegisterVerifyPage /> },
              { path: 'shop', element: <RegisterShopPage /> },
            ],
          },
        ],
      },
      { path: 'reset-password', element: <ResetPasswordPage /> },
      // Staff invitation link (D52): also for a person already signed in (to another shop).
      { path: 'invitation', element: <AcceptInvitationPage /> },
    ],
  },
  {
    element: <RequireAuth area="shop" />,
    children: [
      {
        path: 'dashboard',
        element: <DashboardLayout />,
        children: [
          { index: true, element: <DashboardHomePage /> },
          { path: 'orders', element: <OrdersPage /> },
          { path: 'orders/:number', element: <OrderDetailPage /> },
          { path: 'customers', element: <CustomersPage /> },
          { path: 'customers/:customerId', element: <CustomerDetailPage /> },
          { path: 'coupons', element: <CouponsPage /> },
          { path: 'subscription', element: <SubscriptionPage /> },
          { path: 'audit', element: <AuditLogPage /> },
          { path: 'team', element: <TeamPage /> },
          { path: 'homepage', element: <HomepageEditorPage /> },
          { path: 'products', element: <ProductsPage /> },
          { path: 'products/new', element: <ProductFormPage /> },
          { path: 'products/:productId', element: <ProductFormPage /> },
          { path: 'categories', element: <CategoriesPage /> },
          { path: 'stock', element: <StockPage /> },
          { path: 'delivery', element: <DeliveryMethodsPage /> },
          { path: 'delivery/new', element: <DeliveryMethodFormPage /> },
          {
            path: 'delivery/:methodId',
            element: <DeliveryMethodFormPage />,
          },
        ],
      },
    ],
  },
  {
    element: <RequireAuth area="platform-admin" />,
    children: [
      {
        path: 'admin',
        element: <AdminLayout />,
        children: [
          { index: true, element: <AdminStoresPage /> },
          { path: 'stores/:storeId', element: <AdminStoreDetailPage /> },
          { path: 'payments', element: <AdminPaymentsPage /> },
          { path: 'subscriptions', element: <AdminSubscriptionsPage /> },
          { path: 'plans', element: <AdminPlansPage /> },
          { path: 'audit', element: <AdminAuditPage /> },
          { path: 'monitoring', element: <AdminMonitoringPage /> },
          { path: 'logs', element: <AdminLogsPage /> },
        ],
      },
    ],
  },
  {
    element: <PlatformLayout />,
    children: [
      { index: true, element: <HomePage /> },
      { path: '*', element: <NotFoundPage /> },
    ],
  },
]

export function createAppRouter() {
  return createBrowserRouter(routes)
}
