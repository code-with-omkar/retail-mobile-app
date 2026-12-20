import { Routes } from '@angular/router';
import { AuthGuard, RoleGuard, NoAuthGuard } from './core/guards/auth.guard';
import { Role } from './core/models/domain.model';
import { ShellComponent } from './layout/shell/shell.component';

export const routes: Routes = [
  {
    path: 'login',
    canActivate: [NoAuthGuard],
    loadComponent: () =>
      import('./features/auth/login/login.component').then(m => m.LoginComponent),
  },
  {
    path: 'forgot-password',
    canActivate: [NoAuthGuard],
    loadComponent: () =>
      import('./features/auth/forgot-password/forgot-password.component').then(m => m.ForgotPasswordComponent),
  },
  {
    path: 'change-password',
    canActivate: [AuthGuard],
    loadComponent: () =>
      import('./features/auth/change-password/change-password.component').then(m => m.ChangePasswordComponent),
  },
  {
    path: '',
    component: ShellComponent,
    canActivate: [AuthGuard],
    children: [
      {
        path: 'admin/dashboard',
        canActivate: [RoleGuard],
        data: { roles: [Role.Admin, Role.ApplicationAdmin] },
        loadComponent: () =>
          import('./features/dashboard/dashboard.component').then(
            m => m.DashboardComponent
          ),
      },
      {
        path: 'dashboard',
        canActivate: [RoleGuard],
        data: { roles: [Role.ApplicationAdmin, Role.Admin] },
        loadComponent: () =>
          import('./features/dashboard/dashboard.component').then(
            m => m.DashboardComponent
          ),
      },
      {
        path: 'catalogue',
        canActivate: [RoleGuard],
        data: { roles: [Role.ApplicationAdmin, Role.Admin, Role.StoreStaff] },
        loadComponent: () =>
          import('./features/catalogue/catalogue.component').then(
            m => m.CatalogueComponent
          ),
      },
      {
        path: 'products',
        canActivate: [RoleGuard],
        data: { roles: [Role.ApplicationAdmin, Role.Admin, Role.StoreStaff] },
        loadComponent: () =>
          import('./features/products/products.component').then(
            m => m.ProductsComponent
          ),
      },
      {
        path: 'orders',
        canActivate: [RoleGuard],
        data: { roles: [Role.ApplicationAdmin, Role.Admin, Role.StoreStaff] },
        loadComponent: () =>
          import('./features/orders/orders.component').then(
            m => m.OrdersComponent
          ),
      },
      {
        path: 'complaints',
        canActivate: [RoleGuard],
        data: { roles: [Role.ApplicationAdmin, Role.Admin, Role.StoreStaff] },
        loadComponent: () =>
          import('./features/complaints/complaints.component').then(
            m => m.ComplaintsComponent
          ),
      },
      {
        path: 'reports',
        canActivate: [RoleGuard],
        data: { roles: [Role.ApplicationAdmin, Role.Admin, Role.StoreStaff] },
        loadComponent: () =>
          import('./features/reports/reports.component').then(
            m => m.ReportsComponent
          ),
      },
      {
        path: 'stock',
        canActivate: [RoleGuard],
        data: { roles: [Role.ApplicationAdmin, Role.Admin, Role.StoreStaff] },
        loadComponent: () =>
          import('./features/stock/stock.component').then(
            m => m.StockComponent
          ),
      },
      {
        path: 'placement',
        canActivate: [RoleGuard],
        data: { roles: [Role.ApplicationAdmin, Role.Admin, Role.StoreStaff] },
        loadComponent: () =>
          import('./features/placement/placement.component').then(
            m => m.PlacementComponent
          ),
      },
      {
        path: 'campaigns',
        canActivate: [RoleGuard],
        data: { roles: [Role.ApplicationAdmin, Role.Admin, Role.StoreStaff] },
        loadComponent: () =>
          import('./features/campaigns/campaigns.component').then(
            m => m.CampaignsComponent
          ),
      },
      {
        path: 'behaviour',
        canActivate: [RoleGuard],
        data: { roles: [Role.ApplicationAdmin, Role.Admin, Role.StoreStaff] },
        loadComponent: () =>
          import('./features/behaviour/behaviour.component').then(
            m => m.BehaviourComponent
          ),
      },
      {
        path: 'today',
        canActivate: [RoleGuard],
        data: { roles: [Role.ApplicationAdmin, Role.Admin, Role.StoreStaff] },
        loadComponent: () =>
          import('./features/today/today.component').then(
            m => m.TodayComponent
          ),
      },
      {
        path: 'delivery-times',
        canActivate: [RoleGuard],
        data: { roles: [Role.ApplicationAdmin, Role.Admin] },
        loadComponent: () =>
          import('./features/delivery-slots/delivery-slots.component').then(
            m => m.DeliverySlotsComponent
          ),
      },
      {
        path: 'categories',
        canActivate: [RoleGuard],
        data: { roles: [Role.ApplicationAdmin, Role.Admin] },
        loadComponent: () =>
          import('./features/categories/categories.component').then(
            m => m.CategoriesComponent
          ),
      },
      {
        path: 'ads',
        canActivate: [RoleGuard],
        data: { roles: [Role.ApplicationAdmin, Role.Admin] },
        loadComponent: () =>
          import('./features/ads/ads.component').then(
            m => m.AdsComponent
          ),
      },
      {
        path: 'coupons',
        canActivate: [RoleGuard],
        data: { roles: [Role.ApplicationAdmin, Role.Admin] },
        loadComponent: () =>
          import('./features/coupons/coupons.component').then(
            m => m.CouponsComponent
          ),
      },
      {
        path: 'referral',
        canActivate: [RoleGuard],
        data: { roles: [Role.ApplicationAdmin, Role.Admin] },
        loadComponent: () =>
          import('./features/referral/referral.component').then(
            m => m.ReferralComponent
          ),
      },
      {
        path: 'dispatch',
        canActivate: [RoleGuard],
        data: { roles: [Role.ApplicationAdmin, Role.Admin] },
        loadComponent: () =>
          import('./features/dispatch/dispatch.component').then(
            m => m.DispatchComponent
          ),
      },
      {
        path: 'home-layout',
        canActivate: [RoleGuard],
        data: { roles: [Role.ApplicationAdmin, Role.Admin] },
        loadComponent: () =>
          import('./features/home-layout/home-layout.component').then(
            m => m.HomeLayoutComponent
          ),
      },
      {
        path: 'suggestions',
        canActivate: [RoleGuard],
        data: { roles: [Role.ApplicationAdmin, Role.Admin] },
        loadComponent: () =>
          import('./features/suggestions/suggestions.component').then(
            m => m.SuggestionsComponent
          ),
      },
      {
        path: 'festivals',
        canActivate: [RoleGuard],
        data: { roles: [Role.ApplicationAdmin, Role.Admin] },
        loadComponent: () =>
          import('./features/festivals/festivals.component').then(
            m => m.FestivalsComponent
          ),
      },
      {
        path: 'commission',
        canActivate: [RoleGuard],
        data: { roles: [Role.ApplicationAdmin, Role.Admin] },
        loadComponent: () =>
          import('./features/commission/commission.component').then(
            m => m.CommissionComponent
          ),
      },
      {
        path: 'admin/users',
        canActivate: [RoleGuard],
        data: { roles: [Role.ApplicationAdmin] },
        loadComponent: () =>
          import('./features/user-master/user-master.component').then(
            m => m.UserMasterComponent
          ),
      },
      {
        path: 'admin/roles',
        canActivate: [RoleGuard],
        data: { roles: [Role.ApplicationAdmin] },
        loadComponent: () =>
          import('./features/role-master/role-master.component').then(
            m => m.RoleMasterComponent
          ),
      },
      {
        path: 'admin/permissions',
        canActivate: [RoleGuard],
        data: { roles: [Role.ApplicationAdmin] },
        loadComponent: () =>
          import('./features/permission-master/permission-master.component').then(
            m => m.PermissionMasterComponent
          ),
      },
      {
        path: 'notifications',
        canActivate: [RoleGuard],
        data: { roles: [Role.ApplicationAdmin, Role.Admin, Role.StoreStaff] },
        loadComponent: () =>
          import('./features/notifications/notifications.component').then(
            m => m.NotificationsComponent
          ),
      },
      {
        path: 'profile',
        loadComponent: () =>
          import('./features/profile/profile.component').then(m => m.ProfileComponent),
      },
      {
        path: 'approvals',
        canActivate: [RoleGuard],
        data: { roles: [Role.StoreStaff] },
        loadComponent: () =>
          import('./features/approvals/approvals.component').then(m => m.ApprovalsComponent),
      },
      {
        path: 'stores',
        canActivate: [RoleGuard],
        data: { roles: [Role.Admin, Role.ApplicationAdmin, Role.StoreStaff] },
        loadComponent: () =>
          import('./features/stores/stores.component').then(
            m => m.StoresComponent
          ),
      },
      {
        path: '',
        redirectTo: 'today',
        pathMatch: 'full',
      },
    ],
  },
  {
    path: 'unauthorized',
    loadComponent: () =>
      import('./features/unauthorized/unauthorized.component').then(
        m => m.UnauthorizedComponent
      ),
  },
  {
    path: '**',
    loadComponent: () =>
      import('./features/not-found/not-found.component').then(
        m => m.NotFoundComponent
      ),
  },
];
