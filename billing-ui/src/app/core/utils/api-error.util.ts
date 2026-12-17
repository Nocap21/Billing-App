import { HttpErrorResponse } from '@angular/common/http';

export function extractApiErrorMessage(err: unknown, fallback: string): string {
  if (!(err instanceof HttpErrorResponse)) {
    return fallback;
  }

  if (err.status === 0) {
    return 'Cannot reach the server.';
  }

  if (err.status === 403) {
    return 'You do not have permission to perform this action.';
  }

  const body = err.error as
    | {
        detail?: string;
        title?: string;
        errors?: Record<string, string[]>;
      }
    | undefined;

  if (body?.errors) {
    const messages = Object.values(body.errors).flat().filter(Boolean);
    if (messages.length > 0) {
      return messages.join(' ');
    }
  }

  if (body?.detail) {
    return body.detail;
  }

  if (body?.title) {
    return body.title;
  }

  return fallback;
}
