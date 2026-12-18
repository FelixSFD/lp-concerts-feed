import { Component, inject, OnInit, signal } from '@angular/core';
import {OidcSecurityService} from 'angular-auth-oidc-client';

import {Card} from 'primeng/card';
import { ButtonDirective } from 'primeng/button';
import { AbstractControl, FormBuilder, FormControl, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import {InputText} from 'primeng/inputtext';
import { InputPassword } from 'primeng/inputpassword';
import { CountryDto, ProblemDetailsDto, UpdateUserProfileDto } from '../../../modules/lpshows-api/v3';
import { Divider } from 'primeng/divider';
import { FloatLabel } from 'primeng/floatlabel';
import { UsersService } from '../../../services/users.service';
import { LocationsService } from '../../../services/locations.service';
import { MessageService } from 'primeng/api';
import { Select } from 'primeng/select';

@Component({
  selector: 'app-user-profile-page',
  imports: [
    Card,
    InputText,
    InputPassword,
    ReactiveFormsModule,
    Divider,
    ButtonDirective,
    FloatLabel,
    Select
  ],
  templateUrl: './edit-user-profile-page.component.html',
  styleUrl: './edit-user-profile-page.component.css'
})
export class EditUserProfilePageComponent implements OnInit {
  private readonly formBuilder = inject(FormBuilder);
  private readonly oidcSecurityService = inject(OidcSecurityService);
  private usersService = inject(UsersService);
  private locationsService = inject(LocationsService);
  private messageService = inject(MessageService);

  userId$ = ""
  email$ = ""

  protected isSavingProfile = signal(false);
  protected isChangingPassword = signal(false);
  protected isSavingPassword = signal(false);
  protected availableCountries = signal<CountryDto[]>([]);

  protected userForm = this.formBuilder.group({
    username: new FormControl('', [Validators.min(3), Validators.required]),
    originCountryCode: new FormControl<string | null>(null, []),
  });

  protected passwordForm = signal(this.formBuilder.nonNullable.group({
    currentPassword: ['', Validators.required],
    newPassword: ['', Validators.required],
    confirmPassword: ['', Validators.required]
  }, { validators: (control: AbstractControl): ValidationErrors | null => {
    const newPassword: unknown = control.get('newPassword')?.value;
    const confirmPassword: unknown = control.get('confirmPassword')?.value;
    return newPassword && confirmPassword && newPassword !== confirmPassword ? { passwordMismatch: true } : null;
  } }));


  ngOnInit(): void {
    this.oidcSecurityService.userData$.subscribe((usr) => {
      console.debug("User -->", usr);
      this.userId$ = usr.userData["sub"];
      this.email$ = usr.userData["email"];
    });

    this.locationsService.getCountries().subscribe((countries) => {
      this.availableCountries.set(countries);
    });

    this.usersService.getCurrentUser().then((usr) => {
      this.userForm.patchValue({
        username: usr.username,
        originCountryCode: usr.originCountryCode,
      });
    });
  }

  protected async onSaveUserProfileClicked() {
    let username = this.userForm.value.username;
    if (!username || username.length < 3) {
      this.messageService.add({ severity: 'error', summary: 'Username is required ant must be at least 3 characters long' });
      return;
    }

    this.isSavingProfile.set(true);
    let request: UpdateUserProfileDto = {
      username: this.userForm.value.username!,
      originCountryCode: this.userForm.value.originCountryCode ?? null
    };
    try {
      await this.usersService.updateCurrentUserProfile(request);
      this.messageService.add({ severity: 'success', summary: 'Successfully updated your profile' });
    } catch (error) {
      let problemDetails = error as ProblemDetailsDto;
      let message = problemDetails.detail;
      this.messageService.add({ severity: 'error', summary: 'Failed to update user profile', detail: message });
    } finally {
      this.isSavingProfile.set(false);
    }
  }

  protected cancelPasswordChange() {
    if (this.isSavingPassword()) {
      return;
    }

    this.passwordForm().reset();
    this.isChangingPassword.set(false);
  }

  protected async onSavePassword() {
    const form = this.passwordForm();
    if (this.isSavingPassword()) {
      return;
    }
    if (form.invalid) {
      form.markAllAsTouched();
      return;
    }

    const { currentPassword, newPassword } = form.getRawValue();
    this.isSavingPassword.set(true);
    try {
      await this.usersService.updatePasswordForCurrentUser(currentPassword, newPassword);
      form.reset();
      this.isChangingPassword.set(false);
      this.messageService.add({ severity: 'success', summary: 'Successfully updated your password' });
    } catch (error) {
      let detail = 'Please try again. If the problem persists, sign in again.';
      if (error instanceof Error && error.name === 'NotAuthorizedException') {
        detail = 'Your current password may be incorrect or your session may have expired. Check your password or sign in again.';
      } else if (error instanceof Error && error.name === 'InvalidPasswordException') {
        detail = error.message || 'The new password does not meet the password requirements.';
      } else if (error instanceof Error && error.name === 'LimitExceededException') {
        detail = 'Too many attempts. Please wait and try again.';
      }
      this.messageService.add({ severity: 'error', summary: 'Failed to update password', detail });
    } finally {
      this.isSavingPassword.set(false);
    }
  }
}
