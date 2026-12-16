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
      {
        path: 'appointments',
        canActivate: [roleGuard(Roles.Admin, Roles.Receptionist, Roles.Doctor, Roles.Nurse)],
        children: [
          { path: '', loadComponent: () => import('./features/appointments/appointment-queue').then(m => m.AppointmentQueue) },
          {
            path: 'new',
            canActivate: [roleGuard(Roles.Admin, Roles.Receptionist)],
            loadComponent: () => import('./features/appointments/book-appointment').then(m => m.BookAppointment),
          },
          {
            path: ':id/reschedule',
            canActivate: [roleGuard(Roles.Admin, Roles.Receptionist)],
            loadComponent: () => import('./features/appointments/book-appointment').then(m => m.BookAppointment),
          },
        ],
      },
      {
        path: 'consultations/:id',
        canActivate: [roleGuard(Roles.Admin, Roles.Doctor, Roles.Nurse)],
        loadComponent: () => import('./features/consultations/consultation-page').then(m => m.ConsultationPage),
      },
      {
        path: 'medicines',
        canActivate: [roleGuard(Roles.Admin)],
        loadComponent: () => import('./features/medicines/medicine-catalog').then(m => m.MedicineCatalog),
      },
      {
        path: 'ipd',
        canActivate: [roleGuard(Roles.Admin, Roles.Receptionist, Roles.Doctor, Roles.Nurse)],
        children: [
          { path: '', loadComponent: () => import('./features/ipd/ipd-board').then(m => m.IpdBoard) },
          { path: 'admissions', loadComponent: () => import('./features/ipd/admissions').then(m => m.Admissions) },
          {
            path: 'admissions/new',
            canActivate: [roleGuard(Roles.Doctor)],
            loadComponent: () => import('./features/ipd/request-admission').then(m => m.RequestAdmission),
          },
          {
            path: 'setup',
            canActivate: [roleGuard(Roles.Admin)],
            loadComponent: () => import('./features/ipd/ward-setup').then(m => m.WardSetup),
          },
        ],
      },
      {
        path: 'staff',
        canActivate: [roleGuard(Roles.Admin)],
        children: [
          { path: '', loadComponent: () => import('./features/staff/staff-list').then(m => m.StaffList) },
          { path: 'new', loadComponent: () => import('./features/staff/staff-form').then(m => m.StaffForm) },
          { path: ':id', loadComponent: () => import('./features/staff/staff-form').then(m => m.StaffForm) },
          { path: ':id/schedule', loadComponent: () => import('./features/staff/schedule-editor').then(m => m.ScheduleEditor) },
        ],
      },
    ],
  },
  { path: '**', redirectTo: '' },
];
