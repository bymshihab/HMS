import { Component, computed, inject } from '@angular/core';
import { RouterLink, RouterLinkActive, RouterOutlet } from '@angular/router';
import { Button } from 'primeng/button';
import { AuthService } from '../core/auth.service';
import { Roles } from '../core/models';

interface NavItem { label: string; icon: string; path: string; roles: readonly string[]; }

/** The menu is filtered by role. The API enforces the same rules; this only hides what would be refused. */
const NAV: NavItem[] = [
  {
    label: 'Patients', icon: 'pi pi-users', path: '/patients',
    roles: [Roles.Admin, Roles.Receptionist, Roles.Doctor, Roles.Nurse, Roles.Billing],
  },
  {
    label: 'Appointments', icon: 'pi pi-calendar', path: '/appointments',
    roles: [Roles.Admin, Roles.Receptionist, Roles.Doctor, Roles.Nurse],
  },
  { label: 'Bed board', icon: 'pi pi-th-large', path: '/ipd', roles: [Roles.Admin, Roles.Receptionist, Roles.Doctor, Roles.Nurse] },
  { label: 'Ward setup', icon: 'pi pi-sitemap', path: '/ipd/setup', roles: [Roles.Admin] },
  { label: 'Medicines', icon: 'pi pi-box', path: '/medicines', roles: [Roles.Admin] },
  { label: 'Staff', icon: 'pi pi-id-card', path: '/staff', roles: [Roles.Admin] },
];

@Component({
  selector: 'app-shell',
  imports: [RouterOutlet, RouterLink, RouterLinkActive, Button],
  templateUrl: './shell.html',
  styleUrl: './shell.scss',
})
export class Shell {
  protected readonly auth = inject(AuthService);
  protected readonly nav = computed(() => NAV.filter(n => this.auth.hasAnyRole(n.roles)));
}
