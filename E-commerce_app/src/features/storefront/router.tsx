import { createBrowserRouter, Navigate, type RouteObject } from 'react-router'
import { StorefrontLayout } from './layout/StorefrontLayout'
import { ShopHomePage } from './pages/ShopHomePage'
import { CataloguePage } from './pages/CataloguePage'
import { ProductPage } from './pages/ProductPage'
import { ShopPageNotFound } from './pages/ShopPageNotFound'
import { CustomerGuestOnly, RequireCustomer } from './customer/guards'
import { CustomerLoginPage } from './customer/CustomerLoginPage'
import { CustomerRegisterPage } from './customer/CustomerRegisterPage'
import { CustomerForgotPasswordPage } from './customer/CustomerForgotPasswordPage'
import { AccountPage } from './customer/AccountPage'
import { OrdersPage } from './account/OrdersPage'
import { OrderDetailPage } from './account/OrderDetailPage'
import { AddressesPage } from './account/AddressesPage'
import { ProfilePage } from './account/ProfilePage'
import { CartPage } from './cart/CartPage'
import { CheckoutPage } from './checkout/CheckoutPage'
import { OrderConfirmedPage } from './checkout/OrderConfirmedPage'

/**
 * Storefront routes, used when the page is opened on a shop's address ("fashion.localhost:5173").
 * The merchant dashboard and the platform pages are not available on a shop's address.
 */
export const storefrontRoutes: RouteObject[] = [
  {
    element: <StorefrontLayout />,
    children: [
      { index: true, element: <ShopHomePage /> },
      { path: 'products', element: <CataloguePage /> },
      { path: 'products/:productId', element: <ProductPage /> },
      { path: 'cart', element: <CartPage /> },
      {
        element: <CustomerGuestOnly />,
        children: [
          { path: 'login', element: <CustomerLoginPage /> },
          { path: 'register', element: <CustomerRegisterPage /> },
          { path: 'forgot-password', element: <CustomerForgotPasswordPage /> },
        ],
      },
      {
        element: <RequireCustomer />,
        children: [
          {
            path: 'account',
            element: <AccountPage />,
            children: [
              { index: true, element: <Navigate to="orders" replace /> },
              { path: 'orders', element: <OrdersPage /> },
              { path: 'orders/:number', element: <OrderDetailPage /> },
              { path: 'addresses', element: <AddressesPage /> },
              { path: 'profile', element: <ProfilePage /> },
            ],
          },
          { path: 'checkout', element: <CheckoutPage /> },
          { path: 'order-confirmed/:number', element: <OrderConfirmedPage /> },
        ],
      },
      { path: '*', element: <ShopPageNotFound /> },
    ],
  },
]

export function createStorefrontRouter() {
  return createBrowserRouter(storefrontRoutes)
}
