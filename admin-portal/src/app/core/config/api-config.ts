/**
 * Where the portal finds the server. The address is read when the page opens, from `app-config.js` next to the built files,
 * so one build serves every environment (see docs/CONFIGURATION.md).
 */
export const LOCAL_API_URL = 'http://localhost:5000/api';

/**
 * The server's address: the configured one (a full http or https address, or a path on the portal's own site). When nothing usable is
 * configured it is the local server on a developer's computer, and "/api" on the portal's own site anywhere else, never someone's localhost.
 */
export function resolveApiBaseUrl(configured: unknown, page: { hostname: string; origin: string }): string {
  const given = typeof configured === 'string' ? configured.trim().replace(/\/+$/, '') : '';
  if (/^https?:\/\/[^/\s]+(\/\S*)?$/i.test(given) || /^\/(?!\/)\S*$/.test(given)) return given;
  if (given) console.error('app-config.js: the API address must start with http://, https:// or /. It was ignored.');
  return ['localhost', '127.0.0.1', '[::1]'].includes(page.hostname) ? LOCAL_API_URL : `${page.origin}/api`;
}

export const API_CONFIG = {
  baseUrl: typeof window === 'undefined' ? LOCAL_API_URL : resolveApiBaseUrl((window as { __API_BASE_URL__?: unknown }).__API_BASE_URL__, window.location),
  endpoints: {
    // Catalog
    categories: '/categories',
    products: '/products',
    productById: (id: string) => `/products/${id}`,
    stores: '/stores',
    nearestStore: '/stores/nearest',
    
    // Orders
    orders: '/orders',
    orderById: (id: string) => `/orders/${id}`,
    
    // Notifications
    notifications: '/customer/notifications',
    markNotificationRead: (id: string) => `/customer/notifications/${id}/read`,
  },
  // Timeouts in milliseconds
  timeout: 30000,
};
