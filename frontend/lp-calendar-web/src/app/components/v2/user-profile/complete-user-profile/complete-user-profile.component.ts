import {Component, EventEmitter, inject, Input, Output, signal} from '@angular/core';
import {MessageService} from 'primeng/api';
import {ButtonDirective} from 'primeng/button';
import {UpdateUserProfileDto} from '../../../../modules/lpshows-api/v3';
import {UsersService} from '../../../../services/users.service';
import {ProfileFormComponent} from '../profile-form/profile-form.component';
import {profileErrorMessage} from '../profile-form/profile-error-message';

/**
 * Completes the signed-in user's profile during registration.
 */
@Component({
  imports: [ButtonDirective, ProfileFormComponent],
  selector: 'app-complete-user-profile',
  styleUrl: './complete-user-profile.component.css',
  templateUrl: './complete-user-profile.component.html',
})
export class CompleteUserProfileComponent {
  private usersService = inject(UsersService);
  private messageService = inject(MessageService);

  protected isSavingProfile = signal(false);

  @Input('visible') isVisible = signal(false);
  @Output('onProfileCompleted') profileCompleted = new EventEmitter<void>();

  protected async saveProfile(request: UpdateUserProfileDto) {
    if (this.isSavingProfile()) {
      return;
    }
    this.isSavingProfile.set(true);
    try {
      await this.usersService.updateCurrentUserProfile(request);
      this.profileCompleted.emit();
    } catch (error) {
      console.error('Failed to update user profile:', error);
      this.messageService.add({
        severity: 'error',
        summary: 'Failed to update user profile',
        detail: profileErrorMessage(error, 'Please try again.'),
      });
    } finally {
      this.isSavingProfile.set(false);
    }
  }
}
