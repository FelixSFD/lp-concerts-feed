import { inject, Injectable } from '@angular/core';
import { MessageService } from 'primeng/api';
import { ProblemDetailsDto } from '../modules/lpshows-api/v3';

/** Creates consistent PrimeNG error toasts from API problem details. */
@Injectable({ providedIn: 'root' })
export class ProblemDetailsToastService {
  private readonly messageService = inject(MessageService);

  /**
   * Adds an error toast using the problem detail, title, or supplied fallback in that order.
   */
  showError(problem: ProblemDetailsDto | null | undefined, summary: string, fallbackDetail?: string): void {
    this.messageService.add({
      severity: 'error',
      summary,
      detail: problem?.detail ?? problem?.title ?? fallbackDetail,
    });
  }
}
