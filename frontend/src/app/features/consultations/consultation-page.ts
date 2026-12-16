import { Component, OnInit, inject, input, numberAttribute, signal } from '@angular/core';
import { FormArray, FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Button } from 'primeng/button';
import { InputText } from 'primeng/inputtext';
import { Message } from 'primeng/message';
import { Select } from 'primeng/select';
import { Textarea } from 'primeng/textarea';
import { problemMessages } from '../../core/problem';
import { Consultation, Medicine, medicineLabel } from './consultation.models';
import { ConsultationService } from './consultation.service';

const num = (min: number, max: number) => new FormControl<number | null>(null, [Validators.min(min), Validators.max(max)]);

const itemGroup = (i?: { medicineId: number; dosage: string; frequency: string; durationDays: number; instructions: string | null }) =>
  new FormGroup({
    medicineId: new FormControl<number | null>(i?.medicineId ?? null, [Validators.required]),
    dosage: new FormControl(i?.dosage ?? '', { nonNullable: true, validators: [Validators.required, Validators.maxLength(50)] }),
    frequency: new FormControl(i?.frequency ?? '', { nonNullable: true, validators: [Validators.required, Validators.maxLength(50)] }),
    durationDays: new FormControl(i?.durationDays ?? 5, { nonNullable: true, validators: [Validators.required, Validators.min(1), Validators.max(365)] }),
    instructions: new FormControl(i?.instructions ?? '', { nonNullable: true, validators: [Validators.maxLength(200)] }),
  });

/** The doctor's working screen for one visit: findings, vitals and prescription. */
@Component({
  selector: 'app-consultation-page',
  imports: [ReactiveFormsModule, RouterLink, InputText, Textarea, Select, Button, Message],
  templateUrl: './consultation-page.html',
  styleUrl: './consultation-page.scss',
})
export class ConsultationPage implements OnInit {
  private readonly service = inject(ConsultationService);

  readonly id = input.required<number, unknown>({ transform: numberAttribute });

  protected readonly consultation = signal<Consultation | null>(null);
  protected readonly medicines = signal<Medicine[]>([]);
  protected readonly saving = signal(false);
  protected readonly savedAt = signal<Date | null>(null);
  protected readonly errors = signal<string[]>([]);
  protected readonly label = medicineLabel;

  protected readonly form = new FormGroup({
    complaint: new FormControl('', { nonNullable: true, validators: [Validators.maxLength(1000)] }),
    bpSystolic: num(50, 300), bpDiastolic: num(30, 200), pulseBpm: num(20, 300), temperatureC: num(25, 45),
    spo2Percent: num(0, 100), weightKg: num(0.5, 500), heightCm: num(20, 260),
    diagnosis: new FormControl('', { nonNullable: true, validators: [Validators.maxLength(1000)] }),
    icdCode: new FormControl('', { nonNullable: true, validators: [Validators.maxLength(10)] }),
    notes: new FormControl('', { nonNullable: true }),
    advice: new FormControl('', { nonNullable: true, validators: [Validators.maxLength(1000)] }),
    items: new FormArray<ReturnType<typeof itemGroup>>([]),
  });

  ngOnInit(): void {
    this.service.get(this.id()).subscribe({
      next: c => this.show(c),
      error: e => this.errors.set(problemMessages(e)),
    });
  }

  protected get readOnly(): boolean { return this.consultation()?.completedAt != null; }

  protected addItem(): void { this.form.controls.items.push(itemGroup()); }
  protected removeItem(i: number): void { this.form.controls.items.removeAt(i); }

  /** Server-side typeahead for the medicine drop-downs; rows already chosen stay in the list. */
  protected searchMedicines(q: string): void {
    this.service.medicines(q).subscribe(found => this.medicines.set(this.withSelected(found)));
  }

  protected save(after?: () => void): void {
    this.form.markAllAsTouched();
    if (this.form.invalid) { this.errors.set(['Fix the highlighted fields first.']); return; }
    const c = this.consultation()!;
    this.saving.set(true);
    this.errors.set([]);

    const v = this.form.getRawValue();
    const blank = (s: string) => (s.trim() === '' ? null : s.trim());
    this.service.save(c.id, {
      complaint: blank(v.complaint), bpSystolic: v.bpSystolic, bpDiastolic: v.bpDiastolic, pulseBpm: v.pulseBpm,
      temperatureC: v.temperatureC, spo2Percent: v.spo2Percent, weightKg: v.weightKg, heightCm: v.heightCm,
      diagnosis: blank(v.diagnosis), icdCode: blank(v.icdCode), notes: blank(v.notes),
    }, v.items.length === 0 ? null : {
      advice: blank(v.advice),
      items: v.items.map(i => ({ ...i, medicineId: i.medicineId!, instructions: blank(i.instructions) })),
    }, c.rowVersion).subscribe({
      next: saved => { this.saving.set(false); this.savedAt.set(new Date()); this.show(saved); after?.(); },
      error: e => { this.saving.set(false); this.errors.set(problemMessages(e)); },
    });
  }

  protected complete(): void {
    if (!confirm('Complete this visit? The record cannot be changed afterwards.')) return;
    this.save(() => {
      this.service.complete(this.id()).subscribe({
        next: c => this.show(c),
        error: e => this.errors.set(problemMessages(e)),
      });
    });
  }

  private show(c: Consultation): void {
    this.consultation.set(c);
    const f = c.consultation;
    this.form.controls.items.clear();
    c.prescription?.items.forEach(i => this.form.controls.items.push(itemGroup(i)));
    this.medicines.set(this.withSelected([]));
    this.form.reset({
      complaint: f.complaint ?? '', bpSystolic: f.bpSystolic, bpDiastolic: f.bpDiastolic, pulseBpm: f.pulseBpm,
      temperatureC: f.temperatureC, spo2Percent: f.spo2Percent, weightKg: f.weightKg, heightCm: f.heightCm,
      diagnosis: f.diagnosis ?? '', icdCode: f.icdCode ?? '', notes: f.notes ?? '', advice: c.prescription?.advice ?? '',
      items: (c.prescription?.items ?? []).map(i => ({ ...i, instructions: i.instructions ?? '' })),
    });
    if (c.completedAt) this.form.disable(); else this.form.enable();
  }

  /** Options always include the medicines already on the prescription so their names keep showing. */
  private withSelected(found: Medicine[]): Medicine[] {
    const chosen = this.consultation()?.prescription?.items ?? [];
    const known = new Map(found.map(m => [m.id, m]));
    for (const i of chosen) {
      if (!known.has(i.medicineId)) known.set(i.medicineId, { id: i.medicineId, name: i.medicineName, genericName: null, form: null, strength: null, isActive: true });
    }
    return [...known.values()];
  }
}
