import { Routes } from '@angular/router';
import { authGuard, roleGuard } from './core/guards';
import { Roles } from './core/models';

export const routes: Routes = [
  { path: 'login', loadComponent: () => import('./features/login/login').then(m => m.Login) },
  {
    path: '',
    canActivate: [authGuard],
    loadComponent: () => import('./layout/shell').then(m => m.Shell),
    children: [
      { path: '', pathMatch: 'full', loadComponent: () => import('./features/home/home').then(m => m.Home) },
      {
        path: 'patients',
        canActivate: [roleGuard(Roles.Admin, Roles.Receptionist, Roles.Doctor, Roles.Nurse, Roles.Billing)],
        children: [
          { path: '', loadComponent: () => import('./features/patients/patient-list').then(m => m.PatientList) },
          {
            path: 'new',
            canActivate: [roleGuard(Roles.Admin, Roles.Receptionist)],
            loadComponent: () => import('./features/patients/patient-form').then(m => m.PatientForm),
          },
          { path: ':id', loadComponent: () => import('./features/patients/patient-form').then(m => m.PatientForm) },
        ],
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
