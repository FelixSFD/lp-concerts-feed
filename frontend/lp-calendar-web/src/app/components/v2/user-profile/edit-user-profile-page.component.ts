import { Component, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import {OidcSecurityService} from 'angular-auth-oidc-client';
import { distinctUntilChanged } from 'rxjs';
import qrcode from 'qrcode-generator';

import {Card} from 'primeng/card';
import { ButtonDirective } from 'primeng/button';
import { AbstractControl, FormBuilder, FormControl, ReactiveFormsModule, ValidationErrors, Validators } from '@angular/forms';
import {InputText} from 'primeng/inputtext';
import { InputPassword } from 'primeng/inputpassword';
import { CountryDto, ProblemDetailsDto, UpdateUserProfileDto } from '../../../modules/lpshows-api/v3';
import { ProblemDetailsToastService } from '../../../services/problem-details-toast.service';
import { Divider } from 'primeng/divider';
import { FloatLabel } from 'primeng/floatlabel';
import { UsersService } from '../../../services/users.service';
import { LocationsService } from '../../../services/locations.service';
import { ConfirmationService, MessageService } from 'primeng/api';
import { Select } from 'primeng/select';
import { Tag } from 'primeng/tag';
import { ConfirmDialog } from 'primeng/confirmdialog';
import { AuthService } from '../../../auth/auth.service';
import { environment } from '../../../../environments/environment';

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
    Select,
    Tag,
    ConfirmDialog
  ],
  templateUrl: './edit-user-profile-page.component.html',
  styleUrl: './edit-user-profile-page.component.css'
})
export class EditUserProfilePageComponent implements OnInit {
  private readonly formBuilder = inject(FormBuilder);
  private readonly oidcSecurityService = inject(OidcSecurityService);
  private readonly authService = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);
  private usersService = inject(UsersService);
  private locationsService = inject(LocationsService);
  private messageService = inject(MessageService);
  private readonly problemDetailsToastService = inject(ProblemDetailsToastService);
  private readonly confirmationService = inject(ConfirmationService);

  userId$ = ""
  private emailRequestId = 0;
  private mfaRequestId = 0;
  private accountSessionId = 0;
  protected currentEmail = signal<{ email: string | null; verified: boolean | null } | null>(null);
  protected isLoadingEmail = signal(false);
  protected isChangingEmail = signal(false);
  protected isVerifyingEmail = signal(false);
  protected isSavingEmail = signal(false);
  protected verificationDestination = signal<string | null>(null);
  protected isSavingProfile = signal(false);
  protected isChangingPassword = signal(false);
  protected isSavingPassword = signal(false);
  protected isDeletingAccount = signal(false);
  protected authenticatorEnabled = signal<boolean | null>(null);
  protected isLoadingAuthenticator = signal(false);
  protected isSavingAuthenticator = signal(false);
  protected authenticatorSecret = signal<string | null>(null);
  protected authenticatorQrCode = signal<string | null>(null);
  protected authenticatorVerified = signal(false);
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

  protected emailForm = signal(this.formBuilder.nonNullable.group({
    email: ['', [Validators.required, Validators.email]]
  }));
  protected verificationForm = signal(this.formBuilder.nonNullable.group({
    code: ['', [Validators.required, Validators.pattern(/\S/)]]
  }));
  protected authenticatorForm = signal(this.formBuilder.nonNullable.group({
    code: ['', [Validators.required, Validators.pattern(/^\d{6}$/)]]
  }));

  ngOnInit(): void {
    this.oidcSecurityService.userData$.subscribe((usr) => {
      console.debug("User -->", usr);
      this.userId$ = usr.userData?.["sub"] ?? '';
    });

    this.authService.accessToken$.pipe(distinctUntilChanged(), takeUntilDestroyed(this.destroyRef)).subscribe(token => {
      if (token) {
        void this.refreshEmail();
        void this.refreshAuthenticatorStatus();
      } else {
        this.emailRequestId++;
        this.mfaRequestId++;
        this.accountSessionId++;
        this.currentEmail.set(null);
        this.isLoadingEmail.set(false);
        this.authenticatorEnabled.set(null);
        this.isLoadingAuthenticator.set(false);
        this.isSavingAuthenticator.set(false);
        this.clearAuthenticatorSetup();
        this.isChangingEmail.set(false);
        this.isVerifyingEmail.set(false);
        this.verificationDestination.set(null);
        this.emailForm().reset();
        this.verificationForm().reset();
      }
    });

    this.destroyRef.onDestroy(() => {
      this.accountSessionId++;
      this.clearAuthenticatorSetup();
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

  protected async refreshEmail() {
    const requestId = ++this.emailRequestId;
    this.isLoadingEmail.set(true);
    try {
      const email = await this.usersService.getCurrentUserEmail();
      if (requestId === this.emailRequestId) {
        this.currentEmail.set(email);
      }
    } catch {
      if (requestId === this.emailRequestId) {
        this.currentEmail.set(null);
        this.messageService.add({ severity: 'error', summary: 'Unable to load email address', detail: 'Please try again or sign in again.' });
      }
    } finally {
      if (requestId === this.emailRequestId) {
        this.isLoadingEmail.set(false);
      }
    }
  }

  protected async refreshAuthenticatorStatus() {
    const requestId = ++this.mfaRequestId;
    this.isLoadingAuthenticator.set(true);
    try {
      const enabled = await this.usersService.isAuthenticatorMfaEnabled();
      if (requestId === this.mfaRequestId) {
        this.authenticatorEnabled.set(enabled);
        if (enabled && this.authenticatorVerified()) this.clearAuthenticatorSetup();
      }
    } catch (error) {
      if (requestId === this.mfaRequestId) {
        this.authenticatorEnabled.set(null);
        this.showAuthenticatorError('Unable to load two-factor authentication status', error);
      }
    } finally {
      if (requestId === this.mfaRequestId) this.isLoadingAuthenticator.set(false);
    }
  }

  protected async startAuthenticatorSetup() {
    if (this.isSavingAuthenticator() || this.authenticatorEnabled() !== false) return;
    const sessionId = this.accountSessionId;
    this.isSavingAuthenticator.set(true);
    try {
      const secret = await this.usersService.associateAuthenticator();
      if (sessionId !== this.accountSessionId) return;
      this.authenticatorSecret.set(secret);
      const issuer = encodeURIComponent('LP Concert Calendar');
      const account = encodeURIComponent(this.currentEmail()?.email || this.userId$ || 'Account');
      const uri = `otpauth://totp/${issuer}:${account}?secret=${encodeURIComponent(secret)}&issuer=${issuer}`;
      try {
        const qr = qrcode(0, 'M');
        qr.addData(uri);
        qr.make();
        const qrCode = qr.createDataURL(4, 16);
        if (sessionId === this.accountSessionId) this.authenticatorQrCode.set(qrCode);
      } catch {
        if (sessionId === this.accountSessionId) {
          this.messageService.add({ severity: 'warn', summary: 'Unable to generate QR code', detail: 'Enter the setup key manually in your authenticator app.' });
        }
      }
    } catch (error) {
      if (sessionId === this.accountSessionId) this.showAuthenticatorError('Unable to start authenticator setup', error);
    } finally {
      if (sessionId === this.accountSessionId) this.isSavingAuthenticator.set(false);
    }
  }

  protected async confirmAuthenticatorSetup() {
    const form = this.authenticatorForm();
    if (this.isSavingAuthenticator() || !this.authenticatorSecret()) return;
    if (form.invalid) {
      form.markAllAsTouched();
      return;
    }
    const sessionId = this.accountSessionId;
    this.isSavingAuthenticator.set(true);
    try {
      await this.usersService.verifyAuthenticator(form.controls.code.value);
      if (sessionId !== this.accountSessionId) return;
      this.authenticatorSecret.set(null);
      this.authenticatorQrCode.set(null);
      form.reset();
      this.authenticatorVerified.set(true);
      await this.finishAuthenticatorSetup(sessionId);
    } catch (error) {
      if (sessionId === this.accountSessionId) this.showAuthenticatorError('Unable to verify authenticator code', error);
    } finally {
      if (sessionId === this.accountSessionId) this.isSavingAuthenticator.set(false);
    }
  }

  protected async retryEnableAuthenticator() {
    if (this.isSavingAuthenticator() || !this.authenticatorVerified()) return;
    const sessionId = this.accountSessionId;
    this.isSavingAuthenticator.set(true);
    try {
      await this.finishAuthenticatorSetup(sessionId);
    } finally {
      if (sessionId === this.accountSessionId) this.isSavingAuthenticator.set(false);
    }
  }

  protected confirmDisableAuthenticator(event: MouseEvent) {
    if (this.isSavingAuthenticator() || this.isLoadingAuthenticator() || this.authenticatorEnabled() !== true) return;
    this.confirmationService.confirm({
      key: 'disableAuthenticator',
      target: event.currentTarget as EventTarget,
      header: 'Disable authenticator app',
      message: 'Disable authenticator-app two-factor authentication? Other enabled methods will remain unchanged.',
      icon: 'pi pi-exclamation-triangle',
      acceptButtonProps: { label: 'Disable', severity: 'danger' },
      rejectButtonProps: { label: 'Cancel', severity: 'secondary' },
      accept: () => void this.disableAuthenticator()
    });
  }

  private async disableAuthenticator() {
    if (this.isSavingAuthenticator() || this.isLoadingAuthenticator() || this.authenticatorEnabled() !== true) return;
    const sessionId = this.accountSessionId;
    this.isSavingAuthenticator.set(true);
    try {
      await this.usersService.disableAuthenticatorMfa();
      if (sessionId !== this.accountSessionId) return;
      this.mfaRequestId++;
      this.isLoadingAuthenticator.set(false);
      this.authenticatorEnabled.set(false);
      this.messageService.add({ severity: 'success', summary: 'Authenticator app disabled' });
    } catch (error) {
      if (sessionId === this.accountSessionId) {
        this.mfaRequestId++;
        this.isLoadingAuthenticator.set(false);
        this.authenticatorEnabled.set(null);
        this.showAuthenticatorError('Unable to confirm authenticator app was disabled', error);
      }
    } finally {
      if (sessionId === this.accountSessionId) this.isSavingAuthenticator.set(false);
    }
  }

  private async finishAuthenticatorSetup(sessionId: number) {
    try {
      await this.usersService.enableAuthenticatorMfa();
      if (sessionId !== this.accountSessionId) return;
      this.mfaRequestId++;
      this.isLoadingAuthenticator.set(false);
      this.authenticatorEnabled.set(true);
      this.clearAuthenticatorSetup();
      this.messageService.add({ severity: 'success', summary: 'Two-factor authentication enabled' });
    } catch (error) {
      if (sessionId === this.accountSessionId) {
        this.mfaRequestId++;
        this.isLoadingAuthenticator.set(false);
        this.authenticatorEnabled.set(null);
        this.showAuthenticatorError('Unable to confirm two-factor authentication was enabled', error);
      }
    }
  }

  protected clearAuthenticatorSetup() {
    this.authenticatorSecret.set(null);
    this.authenticatorQrCode.set(null);
    this.authenticatorVerified.set(false);
    this.authenticatorForm().reset();
  }

  private showAuthenticatorError(summary: string, error: unknown) {
    let detail = 'Please try again. If the problem persists, sign in again.';
    if (error instanceof Error) {
      switch (error.name) {
        case 'CodeMismatchException':
        case 'EnableSoftwareTokenMFAException': detail = 'The code is incorrect. Check your authenticator app and try again.'; break;
        case 'SoftwareTokenMFANotFoundException':
        case 'InvalidUserPoolConfigurationException': detail = 'Authenticator-app MFA is not available for this user pool.'; break;
        case 'InvalidParameterException': detail = 'Cognito rejected this request. Check whether MFA is required by the user pool.'; break;
        case 'TooManyRequestsException':
        case 'LimitExceededException': detail = 'Too many attempts. Please wait and try again.'; break;
        case 'NotAuthorizedException': detail = 'Your session may have expired or lacks permission. Sign in again.'; break;
        case 'UserNotFoundException': detail = 'This account no longer exists in Cognito. Sign in again.'; break;
      }
    }
    this.messageService.add({ severity: 'error', summary, detail });
  }

  protected cancelEmailChange() {
    if (this.isSavingEmail()) return;
    this.emailForm().reset();
    this.isChangingEmail.set(false);
  }

  protected async onSaveEmail() {
    const form = this.emailForm();
    if (this.isSavingEmail()) return;
    if (form.invalid) {
      form.markAllAsTouched();
      return;
    }

    this.isSavingEmail.set(true);
    try {
      const delivery = await this.usersService.updateEmailForCurrentUser(form.controls.email.value.trim());
      form.reset();
      this.isChangingEmail.set(false);
      if (delivery) {
        this.verificationDestination.set(delivery.Destination ?? null);
        this.verificationForm().reset();
        this.isVerifyingEmail.set(true);
        this.messageService.add({ severity: 'info', summary: 'Verification code sent', detail: 'Enter the code to verify the email address.' });
      } else {
        this.messageService.add({ severity: 'success', summary: 'Email update requested' });
      }
      await this.refreshEmail();
    } catch (error) {
      this.showEmailError('Failed to update email address', error);
    } finally {
      this.isSavingEmail.set(false);
    }
  }

  protected async sendEmailVerificationCode() {
    if (this.isSavingEmail()) return;
    this.isSavingEmail.set(true);
    try {
      const delivery = await this.usersService.sendEmailVerificationCode();
      this.verificationDestination.set(delivery?.Destination ?? null);
      this.verificationForm().reset();
      this.isVerifyingEmail.set(true);
      this.messageService.add({ severity: 'info', summary: 'Verification code sent' });
    } catch (error) {
      this.showEmailError('Failed to send verification code', error);
    } finally {
      this.isSavingEmail.set(false);
    }
  }

  protected async verifyEmail() {
    const form = this.verificationForm();
    if (this.isSavingEmail()) return;
    if (form.invalid || !form.controls.code.value.trim()) {
      form.markAllAsTouched();
      return;
    }
    this.isSavingEmail.set(true);
    try {
      await this.usersService.verifyCurrentUserEmail(form.controls.code.value.trim());
      form.reset();
      this.isVerifyingEmail.set(false);
      this.verificationDestination.set(null);
      this.messageService.add({ severity: 'success', summary: 'Email address verified' });
      await this.refreshEmail();
    } catch (error) {
      this.showEmailError('Failed to verify email address', error);
    } finally {
      this.isSavingEmail.set(false);
    }
  }

  private showEmailError(summary: string, error: unknown) {
    let detail = 'Please try again. If the problem persists, sign in again.';
    if (error instanceof Error) {
      switch (error.name) {
        case 'CodeMismatchException': detail = 'The verification code is incorrect.'; break;
        case 'ExpiredCodeException': detail = 'The verification code has expired. Request a new code.'; break;
        case 'AliasExistsException': detail = 'This email address is already associated with another account.'; break;
        case 'TooManyRequestsException':
        case 'LimitExceededException': detail = 'Too many attempts. Please wait and try again.'; break;
        case 'CodeDeliveryFailureException': detail = 'The verification code could not be delivered.'; break;
        case 'NotAuthorizedException': detail = 'Your session may have expired or lacks permission. Sign in again.'; break;
      }
    }
    this.messageService.add({ severity: 'error', summary, detail });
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
      this.problemDetailsToastService.showError(problemDetails, 'Failed to update user profile');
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

  protected confirmDeleteAccount(event: MouseEvent) {
    if (this.isDeletingAccount()) return;
    this.confirmationService.confirm({
      key: 'deleteAccount',
      target: event.currentTarget as EventTarget,
      header: 'Delete account',
      message: 'Your account will be permanently deleted and cannot be restored. Are you sure you want to delete your account?',
      icon: 'pi pi-exclamation-triangle',
      acceptButtonProps: { label: 'Delete account', severity: 'danger' },
      rejectButtonProps: { label: 'Cancel', severity: 'secondary' },
      accept: () => void this.deleteAccount()
    });
  }

  private async deleteAccount() {
    if (this.isDeletingAccount()) return;
    this.isDeletingAccount.set(true);
    try {
      await this.usersService.deleteCurrentCognitoUser();
    } catch (error) {
      const detail = error instanceof Error && error.name === 'NotAuthorizedException'
        ? 'Your session may have expired or lacks permission. Sign in again and retry.'
        : 'Please try again. If the problem persists, sign in again.';
      this.messageService.add({ severity: 'error', summary: 'Failed to delete account', detail });
      this.isDeletingAccount.set(false);
      return;
    }

    this.oidcSecurityService.logoffLocal();
    window.location.href = environment.cognitoLogoutUrl;
  }
}
