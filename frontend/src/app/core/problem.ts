import { HttpErrorResponse } from '@angular/common/http';
import { ProblemDetails } from './models';

/** Turns an API error into messages a person can read. */
export function problemMessages(err: unknown): string[] {
  if (!(err instanceof HttpErrorResponse)) return ['Something went wrong. Please try again.'];
  if (err.status === 0) return ['Cannot reach the server.'];
  if (err.status === 403) return ['You do not have permission to do this.'];
  const body = err.error as ProblemDetails | null;
  if (body?.errors) return Object.values(body.errors).flat();
  return [body?.detail ?? body?.title ?? 'Something went wrong. Please try again.'];
}
