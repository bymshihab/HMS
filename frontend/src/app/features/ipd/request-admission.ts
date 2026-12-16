import { Component, inject, signal } from '@angular/core';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { Button } from 'primeng/button';
import { InputText } from 'primeng/inputtext';
import { Message } from 'primeng/message';
import { problemMessages } from '../../core/problem';
import { PatientPicker } from '../patients/patient-picker';
import { PatientSummary } from '../patients/patient.models';
import { IpdService } from './ipd.service';

@Component({
  selector: 'app-request-admission',
  imports: [ReactiveFormsModule, RouterLink, InputText, Button, Message, PatientPicker],
  template: `
    <header class="page-header">
      <h1>Request admission</h1>
      <a routerLink="/ipd/admissions">Back to admissions</a>
    </header>
    @if (error()) { <p-message severity="error" [text]="error()!" /> }
    <form class="form" (ngSubmit)="save()">
      <fieldset>
        <legend>Patient</legend>
        <app-patient-picker [selected]="patient()" (picked)="patient.set($event)" />
      </fieldset>
      <label>Reason for admission
        <input pInputText [formControl]="reason" maxlength="500" />
      </label>
      <p-button type="submit" label="Request admission" icon="pi pi-check" [loading]="saving()" />
    </form>
  `,
})
export class RequestAdmission {
  private readonly ipd = inject(IpdService);
  private readonly router = inject(Router);

  protected readonly patient = signal<PatientSummary | null>(null);
  protected readonly reason = new FormControl('', { nonNullable: true });
  protected readonly saving = signal(false);
  protected readonly error = signal<string | null>(null);

  protected save(): void {
    const patient = this.patient();
    if (!patient) { this.error.set('Choose a patient first.'); return; }
    this.saving.set(true);
    this.error.set(null);
    this.ipd.requestAdmission(patient.id, this.reason.value.trim() || null).subscribe({
      next: () => void this.router.navigateByUrl('/ipd/admissions'),
      error: e => { this.saving.set(false); this.error.set(problemMessages(e)[0]); },
    });
  }
}
