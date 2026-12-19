import {Component, inject, signal} from '@angular/core';
import {takeUntilDestroyed} from '@angular/core/rxjs-interop';
import {ActivatedRoute, RouterLink} from '@angular/router';
import {MessageService} from 'primeng/api';
import {ButtonDirective} from 'primeng/button';
import {Card} from 'primeng/card';
import {Message} from 'primeng/message';
import {catchError, combineLatest, EMPTY, startWith, Subject, switchMap} from 'rxjs';
import {UpdateUserProfileDto, UserDto} from '../../../../../modules/lpshows-api/v3';
import {UsersService} from '../../../../../services/users.service';
import {ProfileFormComponent} from '../../../user-profile/profile-form/profile-form.component';
import {profileErrorMessage} from '../../../user-profile/profile-form/profile-error-message';

/**
 * Allows authorized administrators to edit a user's profile.
 */
@Component({
  selector: 'app-edit-user-page',
  imports: [ButtonDirective, Card, Message, ProfileFormComponent, RouterLink],
  templateUrl: './edit-user-page.component.html',
  styleUrl: './edit-user-page.component.css',
})
export class EditUserPageComponent {
  private route = inject(ActivatedRoute);
  private usersService = inject(UsersService);
  private messageService = inject(MessageService);
  private retryLoad = new Subject<void>();

  protected user = signal<UserDto | null>(null);
  protected isLoading = signal(true);
  protected loadError = signal<string | null>(null);
  protected isSaving = signal(false);

  constructor() {
    combineLatest([this.route.paramMap, this.retryLoad.pipe(startWith(undefined))]).pipe(
      switchMap(([params]) => {
        this.user.set(null);
        this.loadError.set(null);
        this.isLoading.set(true);
        const id = params.get('id');
        if (!id) {
          this.isLoading.set(false);
          this.loadError.set('No user ID was provided.');
          return EMPTY;
        }
        return this.usersService.getUserById(id).pipe(
          catchError((error: unknown) => {
            console.error('Failed to load user:', error);
            this.loadError.set(profileErrorMessage(error, 'Could not load this user. Please try again.'));
            this.isLoading.set(false);
            return EMPTY;
          }),
        );
      }),
      takeUntilDestroyed(),
    ).subscribe(user => {
      this.user.set(user);
      this.isLoading.set(false);
    });
  }

  protected retry() {
    this.retryLoad.next();
  }

  protected async saveProfile(request: UpdateUserProfileDto) {
    const user = this.user();
    if (!user || this.isSaving()) {
      return;
    }
    this.isSaving.set(true);
    try {
      await this.usersService.updateUserProfile(user.id, request);
      this.messageService.add({severity: 'success', summary: 'User updated successfully'});
    } catch (error) {
      console.error('Failed to update user:', error);
      this.messageService.add({
        severity: 'error',
        summary: 'Could not save user',
        detail: profileErrorMessage(error, 'Please try again.'),
      });
    } finally {
      this.isSaving.set(false);
    }
  }
}
