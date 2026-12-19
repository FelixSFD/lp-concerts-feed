import { effect, inject, Injectable, signal } from '@angular/core';
import { ProblemDetailsDto, UpdateUserProfileDto, UserDto, UserListResponseDto, UsersApi } from '../modules/lpshows-api/v3';
import { environment } from '../../environments/environment';
import { addAuthentication } from '../auth/auth.config';
import { firstValueFrom, map } from 'rxjs';
import { OidcSecurityService } from 'angular-auth-oidc-client';
import { getRequestIdParameter } from '../helper/cache-parameter-helper';
import {
  AssociateSoftwareTokenCommand,
  ChangePasswordCommand,
  CognitoIdentityProviderClient,
  DeleteUserCommand,
  GetUserAttributeVerificationCodeCommand,
  GetUserCommand,
  SetUserMFAPreferenceCommand,
  UpdateUserAttributesCommand,
  VerifySoftwareTokenCommand,
  VerifyUserAttributeCommand
} from '@aws-sdk/client-cognito-identity-provider';
import { AuthService } from '../auth/auth.service';

@Injectable({
  providedIn: 'root'
})
export class UsersService {
  private oidcService = inject(OidcSecurityService);
  private authService = inject(AuthService);
  private usersApi = inject(UsersApi);
  private cognito = new CognitoIdentityProviderClient({
    region: 'eu-central-1'
  });

  private currentUserSignal = signal<UserDto | null | undefined>(undefined);
  private didLoadProfileSignal = signal(false);

  private authChangedEffect = effect(async () => {
    if (this.oidcService.authenticated().isAuthenticated) {
      try {
        let current = await this.getCurrentUser();
        this.currentUserSignal.set(current);
        this.didLoadProfileSignal.set(true);
      } catch (e) {
        console.warn('Error getting current user:', e);
        let problemDetails = e as ProblemDetailsDto;
        if (problemDetails.status == 404) {
          console.info('User is logged in but has no profile yet. Setting current user to null');
          this.currentUserSignal.set(null);
          this.didLoadProfileSignal.set(true);
        }
      }
    } else {
      this.currentUserSignal.set(null);
      this.didLoadProfileSignal.set(false);
    }
  });

  constructor() {
    this.usersApi.configuration.basePath = environment.apiBaseUrl;
    addAuthentication(this.usersApi);
  }

  /**
   * Returns a readonly signal of the current user.
   */
  get currentUser() {
    return this.currentUserSignal.asReadonly();
  }

  get didLoadProfile() {
    return this.didLoadProfileSignal.asReadonly();
  }

  /**
   * Returns information about the current user.
   */
  getCurrentUser() {
    return firstValueFrom(
      this.usersApi.getCurrentUser()
    );
  }

  /**
   * Updates the profile of the current user.
   * @param request new data for the profile
   */
  updateCurrentUserProfile(request: UpdateUserProfileDto) {
    return firstValueFrom(
      this.usersApi.updateCurrentUserProfile(request)
    );
  }

  /**
   * Returns a list of suggested usernames.
   */
  getSuggestedUsernames() {
    return firstValueFrom(
      this.usersApi.getSuggestedUserNames()
    );
  }

  /**
   * Returns a page of users matching the username filter.
   */
  getUsers(username: string | undefined, limit: number, skip: number) {
    return this.usersApi.getUsers(getRequestIdParameter(false), username, limit, skip).pipe(
      map(response => {
        // The generated client incorrectly types this endpoint as a single UserDto.
        const body: unknown = response;
        if (typeof body !== 'object' || body === null || !('users' in body) ||
            !Array.isArray(body.users) || !body.users.every((user: unknown) =>
              typeof user === 'object' && user !== null &&
              'id' in user && typeof user.id === 'string' &&
              'username' in user && typeof user.username === 'string') ||
            !('metadata' in body) || typeof body.metadata !== 'object' || body.metadata === null ||
            !('totalElements' in body.metadata) || typeof body.metadata.totalElements !== 'number') {
          throw new Error('Invalid users list response');
        }
        return body as UserListResponseDto;
      })
    );
  }

  /**
   * Returns an up-to-date user profile for administrators.
   */
  getUserById(userId: string) {
    return this.usersApi.getUserById(userId, getRequestIdParameter(false));
  }

  /**
   * Updates a user's profile as an administrator.
   */
  updateUserProfile(userId: string, request: UpdateUserProfileDto) {
    return firstValueFrom(this.usersApi.updateUserProfile(userId, request));
  }

  /**
   * Returns public information about a user.
   * @param userId ID of the user
   */
  getPublicProfileById(userId: string) {
    return firstValueFrom(
      this.usersApi.getPublicUserById(userId)
    );
  }

  /**
   * Updates the password of the current user using AWS Cognito.
   * @param oldPassword the old password of the user
   * @param newPassword the new password of the user
   * @throws Error if the user is not authenticated or if the password update fails
   */
  async updatePasswordForCurrentUser(oldPassword: string, newPassword: string) {
    if (!this.authService.accessToken) {
      throw new Error('Cannot update password: user is not authenticated');
    }

    await this.cognito.send(new ChangePasswordCommand({
      AccessToken: this.authService.accessToken,
      PreviousPassword: oldPassword,
      ProposedPassword: newPassword
    }));
  }

  /** Returns the current Cognito email address and its verification state. */
  async getCurrentUserEmail(): Promise<{ email: string | null; verified: boolean | null }> {
    const response = await this.cognito.send(new GetUserCommand({ AccessToken: this.getCognitoAccessToken() }));
    const email = response.UserAttributes?.find(attribute => attribute.Name === 'email')?.Value ?? null;
    const verified = response.UserAttributes?.find(attribute => attribute.Name === 'email_verified')?.Value;
    return { email, verified: !email ? null : verified === 'true' ? true : verified === 'false' ? false : null };
  }

  /** Requests an email change and returns the verification-code delivery details, if any. */
  async updateEmailForCurrentUser(email: string) {
    const response = await this.cognito.send(new UpdateUserAttributesCommand({
      AccessToken: this.getCognitoAccessToken(),
      UserAttributes: [{ Name: 'email', Value: email }]
    }));
    return response.CodeDeliveryDetailsList?.find(detail => detail.AttributeName === 'email') ?? null;
  }

  /** Requests a verification code for the current user's email address. */
  async sendEmailVerificationCode() {
    const response = await this.cognito.send(new GetUserAttributeVerificationCodeCommand({
      AccessToken: this.getCognitoAccessToken(),
      AttributeName: 'email'
    }));
    return response.CodeDeliveryDetails;
  }

  /** Confirms a verification code for the current user's email address. */
  async verifyCurrentUserEmail(code: string) {
    await this.cognito.send(new VerifyUserAttributeCommand({
      AccessToken: this.getCognitoAccessToken(),
      AttributeName: 'email',
      Code: code
    }));
  }

  /** Returns whether authenticator-app MFA is enabled for the current user. */
  async isAuthenticatorMfaEnabled(): Promise<boolean> {
    const response = await this.cognito.send(new GetUserCommand({ AccessToken: this.getCognitoAccessToken() }));
    return response.UserMFASettingList?.includes('SOFTWARE_TOKEN_MFA') ?? false;
  }

  /** Creates a setup key for the current user's authenticator app. */
  async associateAuthenticator(): Promise<string> {
    const response = await this.cognito.send(new AssociateSoftwareTokenCommand({ AccessToken: this.getCognitoAccessToken() }));
    if (!response.SecretCode) {
      throw new Error('Cognito did not return an authenticator setup key');
    }
    return response.SecretCode;
  }

  /** Verifies the authenticator app's one-time code with Cognito. */
  async verifyAuthenticator(code: string): Promise<void> {
    const response = await this.cognito.send(new VerifySoftwareTokenCommand({
      AccessToken: this.getCognitoAccessToken(),
      UserCode: code
    }));
    if (response.Status !== 'SUCCESS') {
      throw new Error('Cognito did not verify the authenticator code');
    }
  }

  /** Enables and selects authenticator-app MFA for the current user. */
  async enableAuthenticatorMfa(): Promise<void> {
    await this.cognito.send(new SetUserMFAPreferenceCommand({
      AccessToken: this.getCognitoAccessToken(),
      SoftwareTokenMfaSettings: { Enabled: true, PreferredMfa: true }
    }));
  }

  /** Disables authenticator-app MFA without changing other MFA methods. */
  async disableAuthenticatorMfa(): Promise<void> {
    await this.cognito.send(new SetUserMFAPreferenceCommand({
      AccessToken: this.getCognitoAccessToken(),
      SoftwareTokenMfaSettings: { Enabled: false, PreferredMfa: false }
    }));
  }

  /** Deletes the current user's Cognito account without deleting the application profile. */
  async deleteCurrentCognitoUser() {
    await this.cognito.send(new DeleteUserCommand({ AccessToken: this.getCognitoAccessToken() }));
  }

  private getCognitoAccessToken(): string {
    const token = this.authService.accessToken;
    if (!token) {
      throw new Error('Cannot manage account: user is not authenticated');
    }
    return token;
  }
}
