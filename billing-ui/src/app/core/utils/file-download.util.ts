import { HttpErrorResponse, HttpResponse } from '@angular/common/http';
import { extractApiErrorMessage } from './api-error.util';

export function extractFilenameFromContentDisposition(
  contentDisposition: string | null,
  fallback: string,
): string {
  if (!contentDisposition) {
    return fallback;
  }

  const utf8Match = /filename\*=UTF-8''([^;]+)/i.exec(contentDisposition);
  if (utf8Match?.[1]) {
    try {
      return decodeURIComponent(utf8Match[1].trim());
    } catch {
      return utf8Match[1].trim();
    }
  }

  const plainMatch = /filename="?([^";]+)"?/i.exec(contentDisposition);
  if (plainMatch?.[1]) {
    return plainMatch[1].trim();
  }

  return fallback;
}

export function saveBlobResponse(response: HttpResponse<Blob>, fallbackFilename: string): void {
  const blob = response.body;
  if (!blob) {
    return;
  }

  const filename = extractFilenameFromContentDisposition(
    response.headers.get('Content-Disposition'),
    fallbackFilename,
  );

  const objectUrl = URL.createObjectURL(blob);
  const anchor = document.createElement('a');
  anchor.href = objectUrl;
  anchor.download = filename;
  anchor.style.display = 'none';
  document.body.appendChild(anchor);
  try {
    anchor.click();
  } finally {
    document.body.removeChild(anchor);
    setTimeout(() => URL.revokeObjectURL(objectUrl), 1000);
  }
}

export async function extractBlobApiErrorMessage(
  err: unknown,
  fallback: string,
): Promise<string> {
  if (err instanceof HttpErrorResponse && err.error instanceof Blob) {
    try {
      const text = await err.error.text();
      if (text) {
        const parsed = JSON.parse(text) as {
          detail?: string;
          title?: string;
          errors?: Record<string, string[]>;
        };
        if (parsed.errors) {
          const messages = Object.values(parsed.errors).flat().filter(Boolean);
          if (messages.length > 0) {
            return messages.join(' ');
          }
        }
        if (parsed.detail) {
          return parsed.detail;
        }
        if (parsed.title) {
          return parsed.title;
        }
      }
    } catch {
      // Fall through to standard extractor
    }
  }

  return extractApiErrorMessage(err, fallback);
}
