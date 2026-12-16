import { Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { Button } from 'primeng/button';
import { Message } from 'primeng/message';
import { TableModule } from 'primeng/table';
import { problemMessages } from '../../core/problem';
import { Staff } from './staff.models';
import { StaffService } from './staff.service';

@Component({
  selector: 'app-staff-list',
  imports: [RouterLink, TableModule, Button, Message],
  templateUrl: './staff-list.html',
})
export class StaffList {
  private readonly staffService = inject(StaffService);

  protected readonly staff = signal<Staff[]>([]);
  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);

  constructor() {
    this.load();
  }

  protected remove(s: Staff): void {
    if (!confirm(`Remove ${s.fullName}? Their login will be switched off.`)) return;
    this.staffService.remove(s.id).subscribe({
      next: () => this.load(),
      error: e => this.error.set(problemMessages(e)[0]),
    });
  }

  private load(): void {
    this.loading.set(true);
    this.staffService.list().subscribe({
      next: s => { this.staff.set(s); this.loading.set(false); },
      error: e => { this.error.set(problemMessages(e)[0]); this.loading.set(false); },
    });
  }
}
