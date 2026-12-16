import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Button } from 'primeng/button';
import { InputText } from 'primeng/inputtext';
import { Message } from 'primeng/message';
import { TableLazyLoadEvent, TableModule } from 'primeng/table';
import { debounceTime, distinctUntilChanged } from 'rxjs';
import { AuthService } from '../../core/auth.service';
import { Roles } from '../../core/models';
import { problemMessages } from '../../core/problem';
import { PatientSummary } from './patient.models';
import { PatientService } from './patient.service';

const PAGE_SIZE = 20;

@Component({
  selector: 'app-patient-list',
  imports: [ReactiveFormsModule, RouterLink, TableModule, InputText, Button, Message],
  templateUrl: './patient-list.html',
  styleUrl: './patient-list.scss',
})
export class PatientList {
  private readonly patients = inject(PatientService);
  protected readonly canRegister = inject(AuthService).hasAnyRole([Roles.Admin, Roles.Receptionist]);

  protected readonly pageSize = PAGE_SIZE;
  protected readonly search = new FormControl('', { nonNullable: true });
  protected readonly items = signal<PatientSummary[]>([]);
  protected readonly total = signal(0);
  protected readonly first = signal(0);
  protected readonly loading = signal(false);
  protected readonly error = signal<string | null>(null);

  constructor() {
    this.search.valueChanges
      .pipe(debounceTime(300), distinctUntilChanged(), takeUntilDestroyed(inject(DestroyRef)))
      .subscribe(() => {
        this.first.set(0);
        this.load();
      });
  }

  protected onLazyLoad(e: TableLazyLoadEvent): void {
    this.first.set(e.first ?? 0);
    this.load();
  }

  private load(): void {
    this.loading.set(true);
    this.error.set(null);
    this.patients.search(this.search.value.trim(), this.first() / PAGE_SIZE + 1, PAGE_SIZE).subscribe({
      next: r => {
        this.items.set(r.items);
        this.total.set(r.total);
        this.loading.set(false);
      },
      error: e => {
        this.error.set(problemMessages(e)[0]);
        this.loading.set(false);
      },
    });
  }
}
