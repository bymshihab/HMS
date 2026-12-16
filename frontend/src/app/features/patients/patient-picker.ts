import { Component, DestroyRef, inject, input, output, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormControl, ReactiveFormsModule } from '@angular/forms';
import { InputText } from 'primeng/inputtext';
import { debounceTime, distinctUntilChanged, filter, switchMap } from 'rxjs';
import { PatientSummary } from './patient.models';
import { PatientService } from './patient.service';

/** Type-ahead patient search. Shows the chosen patient until the user asks to change. */
@Component({
  selector: 'app-patient-picker',
  imports: [ReactiveFormsModule, InputText],
  template: `
    @if (selected(); as p) {
      <p><strong>{{ p.firstName }} {{ p.lastName }}</strong> <small>{{ p.mrn }}</small>
        @if (changeable()) { <a href="#" (click)="$event.preventDefault(); clear()">Change</a> }
      </p>
    } @else {
      <input pInputText type="search" [formControl]="search" placeholder="Search by name, phone or MRN" aria-label="Find patient" />
      <ul class="matches">
        @for (m of matches(); track m.id) {
          <li><a href="#" (click)="$event.preventDefault(); choose(m)">
            {{ m.mrn }} {{ m.lastName }}, {{ m.firstName }} ({{ m.dateOfBirth }}, {{ m.phone }})
          </a></li>
        }
      </ul>
    }
  `,
})
export class PatientPicker {
  private readonly patients = inject(PatientService);

  readonly selected = input<PatientSummary | null>(null);
  readonly changeable = input(true);
  readonly picked = output<PatientSummary | null>();

  protected readonly search = new FormControl('', { nonNullable: true });
  protected readonly matches = signal<PatientSummary[]>([]);

  constructor() {
    this.search.valueChanges.pipe(
      debounceTime(300), distinctUntilChanged(), filter(q => q.trim().length >= 2),
      switchMap(q => this.patients.search(q.trim(), 1, 8)),
      takeUntilDestroyed(inject(DestroyRef)),
    ).subscribe(r => this.matches.set(r.items));
  }

  protected choose(p: PatientSummary): void { this.matches.set([]); this.search.setValue('', { emitEvent: false }); this.picked.emit(p); }
  protected clear(): void { this.picked.emit(null); }
}
