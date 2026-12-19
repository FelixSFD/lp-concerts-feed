import {HttpErrorResponse} from '@angular/common/http';

/**
 * Extracts a useful message from either an HTTP error or an intercepted problem response.
 */
export function profileErrorMessage(error: unknown, fallback: string): string {
  const body: unknown = error instanceof HttpErrorResponse ? error.error : error;
  if (typeof body === 'object' && body !== null) {
    if ('detail' in body && typeof body.detail === 'string' && body.detail) {
      return body.detail;
    }
    if ('title' in body && typeof body.title === 'string' && body.title) {
      return body.title;
    }
  }
  const status = error instanceof HttpErrorResponse ? error.status :
    typeof body === 'object' && body !== null && 'status' in body ? body.status : undefined;
  if (status === 401) return 'Your session is not valid. Please log in and try again.';
  if (status === 403) return 'You do not have permission to access this user.';
  if (status === 404) return 'This user was not found.';
  return fallback;
}
