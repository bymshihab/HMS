import { DatePipe } from '@angular/common';
import { Component, OnInit, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { Button } from 'primeng/button';
import { Message } from 'primeng/message';
import { Select } from 'primeng/select';
import { TableModule } from 'primeng/table';
import { AuthService } from '../../core/auth.service';
import { Roles } from '../../core/models';
import { problemMessages } from '../../core/problem';
import { Admission, BedOption } from './ipd.models';
import { IpdService } from './ipd.service';

/** Open admissions with the actions each role may take. */
@Component({
  selector: 'app-admissions',
  imports: [FormsModule, RouterLink, DatePipe, TableModule, Button, Message, Select],
  templateUrl: './admissions.html',
})
export class Admissions implements OnInit {
  private readonly ipd = inject(IpdService);
  private readonly auth = inject(AuthService);

  protected readonly canRequest = this.auth.hasAnyRole([Roles.Doctor]);
  protected readonly canAdmit = this.auth.hasAnyRole([Roles.Admin, Roles.Nurse, Roles.Receptionist]);
  protected readonly canTransfer = this.auth.hasAnyRole([Roles.Admin, Roles.Nurse]);
  protected readonly canDischarge = this.auth.hasAnyRole([Roles.Admin, Roles.Doctor]);

  protected readonly items = signal<Admission[]>([]);
  protected readonly freeBeds = signal<BedOption[]>([]);
  /** The bed picked per admission row. */
  protected readonly chosen = signal<Record<number, number | null>>({});
  protected readonly loading = signal(true);
  protected readonly error = signal<string | null>(null);

  ngOnInit(): void { this.load(); }

  protected choose(id: number, bedId: number | null): void { this.chosen.update(c => ({ ...c, [id]: bedId })); }

  protected admit(a: Admission): void { this.bedAction(a, bedId => this.ipd.admit(a.id, bedId)); }
  protected transfer(a: Admission): void { this.bedAction(a, bedId => this.ipd.transfer(a.id, bedId)); }

  protected discharge(a: Admission): void {
    const summary = prompt(`Discharge summary for ${a.patientName}:`);
    if (summary?.trim()) this.act(this.ipd.discharge(a.id, summary.trim()));
  }

  protected cancel(a: Admission): void {
    if (confirm(`Cancel the admission request for ${a.patientName}?`)) this.act(this.ipd.cancel(a.id));
  }

  private bedAction(a: Admission, call: (bedId: number) => ReturnType<IpdService['admit']>): void {
    const bedId = this.chosen()[a.id];
    if (!bedId) { this.error.set('Choose a bed first.'); return; }
    this.act(call(bedId));
  }

  private act(request: ReturnType<IpdService['admit']>): void {
    this.error.set(null);
    request.subscribe({ next: () => this.load(), error: e => { this.error.set(problemMessages(e)[0]); this.load(); } });
  }

  private load(): void {
    this.loading.set(true);
    this.ipd.admissions().subscribe({
      next: a => { this.items.set(a); this.loading.set(false); },
      error: e => { this.error.set(problemMessages(e)[0]); this.loading.set(false); },
    });
    this.ipd.board().subscribe(b => this.freeBeds.set(
      b.wards.flatMap(w => w.beds.filter(x => x.status === 'Available').map(x => ({ id: x.id, label: `${w.name} · ${x.bedNo}` })))));
    this.chosen.set({});
  }
}
