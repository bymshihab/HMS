import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';
import { Message } from 'primeng/message';
import { catchError, of, switchMap, timer } from 'rxjs';
import { AuthService } from '../../core/auth.service';
import { Roles } from '../../core/models';
import { problemMessages } from '../../core/problem';
import { BedStatus, Board, BoardBed } from './ipd.models';
import { IpdService } from './ipd.service';

const REFRESH_MS = 5000; // PRD: the board reflects changes within 5 seconds

/** Live bed occupancy. Polls the API; a failed poll keeps the last good picture and tries again. */
@Component({
  selector: 'app-ipd-board',
  imports: [RouterLink, Message],
  templateUrl: './ipd-board.html',
  styleUrl: './ipd-board.scss',
})
export class IpdBoard {
  private readonly ipd = inject(IpdService);
  protected readonly canManageBeds = inject(AuthService).hasAnyRole([Roles.Admin, Roles.Nurse]);

  protected readonly board = signal<Board | null>(null);
  protected readonly stale = signal(false);
  protected readonly error = signal<string | null>(null);
  protected readonly updatedAt = signal<Date | null>(null);

  constructor() {
    timer(0, REFRESH_MS).pipe(
      switchMap(() => this.ipd.board().pipe(catchError(() => { this.stale.set(true); return of(null); }))),
      takeUntilDestroyed(inject(DestroyRef)),
    ).subscribe(b => {
      if (!b) return;
      this.board.set(b);
      this.stale.set(false);
      this.updatedAt.set(new Date());
    });
  }

  protected setStatus(bed: BoardBed, status: BedStatus): void {
    this.error.set(null);
    this.ipd.setBedStatus(bed.id, status, bed.rowVersion).subscribe({
      next: () => this.refresh(),
      error: e => { this.error.set(problemMessages(e)[0]); this.refresh(); },
    });
  }

  private refresh(): void { this.ipd.board().subscribe(b => this.board.set(b)); }
}
