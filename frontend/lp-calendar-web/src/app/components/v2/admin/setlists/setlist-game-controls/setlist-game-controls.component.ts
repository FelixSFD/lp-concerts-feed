import { Component, effect, inject, input, signal } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import { ConfirmationService, MessageService } from 'primeng/api';
import { ButtonDirective } from 'primeng/button';
import { ProblemDetailsDto } from '../../../../../modules/lpshows-api/v3';
import { ProblemDetailsToastService } from '../../../../../services/problem-details-toast.service';
import { SetlistGameService } from '../../../../../services/setlist-game.service';
import { Tooltip } from 'primeng/tooltip';

@Component({
  selector: 'app-setlist-game-controls',
  imports: [ButtonDirective, Tooltip],
  templateUrl: './setlist-game-controls.component.html',
})
export class SetlistGameControlsComponent {
  readonly concertId = input.required<string | null>({ alias: 'concert-id' });
  readonly setlistId = input.required<number>({ alias: 'setlist-id' });

  private readonly confirmationService = inject(ConfirmationService);
  private readonly messageService = inject(MessageService);
  private readonly problemDetailsToastService = inject(ProblemDetailsToastService);
  private readonly setlistGameService = inject(SetlistGameService);

  protected readonly isMainSetlist = signal<boolean | null>(null);

  constructor() {
    effect(() => {
      void this.reloadMainSetlistStatus();
    });
  }

  /**
   * Reloads whether the setlist is designated as the main setlist for the concert.
   */
  async reloadMainSetlistStatus(): Promise<void> {
    const concertId = this.concertId();
    const setlistId = this.setlistId();

    if (!concertId) {
      this.isMainSetlist.set(null);
      return;
    }

    this.isMainSetlist.set(null);
    try {
      const isMainSetlist = await this.setlistGameService.IsMainSetlistForConcert(setlistId, concertId);
      if (this.concertId() === concertId && this.setlistId() === setlistId) {
        this.isMainSetlist.set(isMainSetlist);
      }
    } catch (err) {
      if (this.concertId() === concertId && this.setlistId() === setlistId) {
        this.isMainSetlist.set(err instanceof HttpErrorResponse && err.status === 404 ? false : null);
      }
    }
  }

  onSetMainSetlistClicked() {
    const concertId = this.concertId();
    const setlistId = this.setlistId();

    if (!concertId) {
      console.debug("Concert ID is not set, cannot set main setlist");
      this.messageService.add({
        severity: 'error',
        summary: 'Failed to set main setlist!',
        detail: 'Concert ID is not set.'
      });
      return;
    }

    this.confirmationService.confirm({
      message: 'Do you want to set this setlist as the main setlist for the concert?\n<br />This will have an effect on the setlist game results.',
      header: 'Set as main setlist',
      icon: 'pi pi-exclamation-triangle',
      acceptLabel: 'Set main setlist',
      acceptButtonProps: {
        severity: 'success'
      },
      acceptIcon: 'pi pi-check',
      rejectLabel: 'Cancel',
      rejectButtonProps: {
        severity: 'secondary',
        outlined: true
      },
      accept: async () => {
        try {
          this.isMainSetlist.set(null);
          await this.setlistGameService.SetMainSetlistForConcert(setlistId, concertId);

          this.messageService.add({
            severity: 'success',
            summary: 'Successfully set main setlist',
          });

          this.reloadMainSetlistStatus().then();
        } catch (err) {
          let errorResponse: ProblemDetailsDto = err as ProblemDetailsDto;
          this.problemDetailsToastService.showError(errorResponse, 'Could not set main setlist');
        }
      }
    });
  }

  onRemoveMainSetlistClicked() {
    const concertId = this.concertId();
    if (!concertId) {
      console.debug("Concert ID is not set, cannot remove main setlist");
      this.messageService.add({
        severity: 'error',
        summary: 'Failed to remove main setlist!',
        detail: 'Concert ID is not set.'
      });
      return;
    }

    this.confirmationService.confirm({
      message: 'Do you want to remove this setlist as the main setlist for the concert?',
      header: 'Remove main setlist',
      icon: 'pi pi-exclamation-triangle',
      acceptLabel: 'Remove main setlist',
      acceptButtonProps: {
        severity: 'danger'
      },
      rejectLabel: 'Cancel',
      rejectButtonProps: {
        severity: 'secondary',
        outlined: true
      },
      accept: async () => {
        try {
          this.isMainSetlist.set(null);
          await this.setlistGameService.UnsetMainSetlist(concertId);

          this.messageService.add({
            severity: 'success',
            summary: 'Successfully removed main setlist',
          });

          this.reloadMainSetlistStatus().then();
        } catch (err) {
          let errorResponse: ProblemDetailsDto = err as ProblemDetailsDto;
          this.problemDetailsToastService.showError(errorResponse, 'Could not remove main setlist');
        }
      }
    });
  }

  /**
   * Opens a confirmation dialog before triggering the final game-result evaluation.
   */
  onTriggerGameResultEvaluationClicked(): void {
    const concertId = this.concertId();
    if (!concertId) {
      this.messageService.add({
        severity: 'error',
        summary: 'Failed to trigger game result evaluation!',
        detail: 'Concert ID is not set.'
      });
      return;
    }

    this.confirmationService.confirm({
      message: 'Do you want to trigger the game result evaluation for this concert?\n<br />' +
        'Only do this if you are sure that this is the complete version of the setlist and we don\'t expect any major changes.',
      header: 'Trigger game result evaluation',
      icon: 'pi pi-exclamation-triangle',
      acceptLabel: 'Finish game',
      acceptButtonProps: {
        severity: 'warn'
      },
      acceptIcon: 'pi pi-check',
      rejectLabel: 'Cancel',
      rejectButtonProps: {
        severity: 'secondary',
        outlined: true
      },
      accept: async () => {
        try {
          await this.setlistGameService.TriggerGameResultEvaluationForConcert(concertId);
          this.messageService.add({
            severity: 'success',
            summary: 'Successfully triggered game result evaluation!',
          });
        } catch (err) {
          const errorResponse = err as ProblemDetailsDto;
          this.problemDetailsToastService.showError(errorResponse, 'Could not trigger game result evaluation');
        }
      }
    });
  }
}
