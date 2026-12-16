import { HttpClient } from '@angular/common/http';
import { Injectable, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Observable, catchError, finalize, firstValueFrom, map, of, shareReplay, tap, throwError } from 'rxjs';
import { AuthResponse, User } from './models';

const REFRESH_KEY = 'hms.refreshToken';

/**
 * The access token lives in memory only. The refresh token is kept in localStorage so a reload can sign back in;
 * that trades some XSS exposure for convenience and is acceptable for this practice project.
 */
@Injectable({ providedIn: 'root' })
export class AuthService {
  private readonly http = inject(HttpClient);
  private readonly router = inject(Router);

  private accessToken: string | null = null;
  private inFlightRefresh$: Observable<AuthResponse> | null = null;

  readonly user = signal<User | null>(null);
  readonly activeBranch = computed(() => {
    const u = this.user();
    return u?.branches.find(b => b.id === u.activeBranchId) ?? null;
  });

  token(): string | null {
    return this.accessToken;
  }

  login(email: string, password: string): Observable<User> {
    return this.http.post<AuthResponse>('/api/auth/login', { email, password }).pipe(
      tap(res => this.accept(res)),
      map(res => res.user),
    );
  }

  /** Exchanges the stored refresh token for new tokens. Concurrent callers share one request. */
  refresh(): Observable<AuthResponse> {
    const stored = localStorage.getItem(REFRESH_KEY);
    if (!stored) return throwError(() => new Error('No refresh token'));
    this.inFlightRefresh$ ??= this.http.post<AuthResponse>('/api/auth/refresh', { refreshToken: stored }).pipe(
      tap(res => this.accept(res)),
      finalize(() => (this.inFlightRefresh$ = null)),
      shareReplay({ bufferSize: 1, refCount: false }),
    );
    return this.inFlightRefresh$;
  }

  /** True when a session exists or could be restored from the stored refresh token. */
  async restore(): Promise<boolean> {
    if (this.accessToken) return true;
    if (!localStorage.getItem(REFRESH_KEY)) return false;
    return firstValueFrom(this.refresh().pipe(map(() => true), catchError(() => { this.clear(); return of(false); })));
  }

  logout(): void {
    const stored = localStorage.getItem(REFRESH_KEY);
    if (stored && this.accessToken) {
      this.http.post('/api/auth/logout', { refreshToken: stored }).pipe(catchError(() => of(null))).subscribe();
    }
    this.clear();
    void this.router.navigateByUrl('/login');
  }

  /** Forgets the session locally (used when the server no longer accepts it). */
  clear(): void {
    this.accessToken = null;
    this.user.set(null);
    localStorage.removeItem(REFRESH_KEY);
  }

  hasAnyRole(roles: readonly string[]): boolean {
    const mine = this.user()?.roles ?? [];
    return roles.some(r => mine.includes(r));
  }

  private accept(res: AuthResponse): void {
    this.accessToken = res.accessToken;
    localStorage.setItem(REFRESH_KEY, res.refreshToken);
    this.user.set(res.user);
  }
}
