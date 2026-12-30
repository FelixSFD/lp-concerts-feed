import { Injectable, signal } from '@angular/core';
import {BehaviorSubject, catchError, map, of, switchMap} from 'rxjs';
import {OidcSecurityService, UserDataResult, LoginResponse} from 'angular-auth-oidc-client';
import {User} from '../data/users/user';
import {UserDto} from '../modules/lpshows-api/v3';

@Injectable({ providedIn: 'root' })
export class AuthService {
  readonly initialized = signal(false);
  readonly initializationError = signal<string | null>(null);
  private isAuthenticatedSubject = new BehaviorSubject<boolean>(false);
  private userDataSubject = new BehaviorSubject<UserDto | null>(null);
  private accessTokenSubject = new BehaviorSubject<string | null>(null);

  /** Public observables you can subscribe to anywhere */
  isAuthenticated$ = this.isAuthenticatedSubject.asObservable();
  userData$ = this.userDataSubject.asObservable();
  accessToken$ = this.accessTokenSubject.asObservable();

  constructor(private oidcSecurityService: OidcSecurityService) {
    // The OIDC client emits an authentication state when tokens are renewed or cleared.
    this.oidcSecurityService.isAuthenticated$.pipe(
      switchMap(({isAuthenticated}) => isAuthenticated
        ? this.oidcSecurityService.getAccessToken().pipe(
          catchError(error => {
            console.warn('Unable to retrieve the access token', error);
            return of(null);
          })
        )
        : of(null))
    ).subscribe(token => this.accessTokenSubject.next(token));

    // Subscribe once to the OIDC observables and propagate updates
    this.oidcSecurityService.checkAuth().subscribe({ next: (loginResponse: LoginResponse) => {
      if (loginResponse.isAuthenticated) {
        this.handleLoginResponse(loginResponse);
        this.initialized.set(true);
      } else {
        console.debug("Check auth failed. Not authenticated. Try refresh if token is available.");
        this.oidcSecurityService.getRefreshToken().subscribe({ next: refreshToken => {
          if (refreshToken) {
            // attempt a programmatic refresh using the library's refresh token flow
            console.debug("Refresh token found. Try refresh...");
            this.oidcSecurityService.forceRefreshSession().subscribe({
              next: res => {
                if (res.isAuthenticated) {
                  this.handleLoginResponse(res);
                } else {
                  this.initializationError.set('Your session could not be restored. Please log in again.');
                }
                this.initialized.set(true);
              },
              error: err => {
                console.warn('refresh failed', err);
                this.initializationError.set('Your session could not be restored. Please log in again.');
                this.initialized.set(true);
              }
            });
          } else {
            this.initialized.set(true);
          }
        }, error: err => this.authInitializationFailed(err) });
      }
    }, error: err => this.authInitializationFailed(err) });

    this.oidcSecurityService.userData$.subscribe((result: UserDataResult) => {
      console.debug("userData changed: ", result);
      if (result?.userData != null) {
        let user = User.fromClaims(result.userData)
        this.userDataSubject.next(user);
      } else {
        this.userDataSubject.next(null);
      }
    });
  }

  private authInitializationFailed(error: unknown): void {
    console.warn('Authentication initialization failed', error);
    this.initializationError.set('Authentication could not be initialized. Reload the page or log in again.');
    this.initialized.set(true);
  }

  /**
   * Pushes the data from the response to the observers
   * @param loginResponse Response from library
   */
  private handleLoginResponse(loginResponse: LoginResponse) {
    this.isAuthenticatedSubject.next(loginResponse.isAuthenticated);
    this.userDataSubject.next(User.fromClaims(loginResponse.userData));
  }

  /**
   * Returns the current access token
   */
  get accessToken() {
    return this.accessTokenSubject.value;
  }

  /**
   * Returns an Observable that returns the list of groups of the current user
   */
  get currentUserGroups() {
    return this.oidcSecurityService.getPayloadFromAccessToken().pipe(map(payload => {
      //console.debug(payload);
      if (payload.hasOwnProperty("cognito:groups")) {
        return payload["cognito:groups"] as string[] ?? [];
      }
      return [];
    }));
  }

  private isMemberOfOrAdmin(group: string) {
    return this.currentUserGroups.pipe(map(groups => groups.some(g => g == group || g == "Admin")));
  }

  /**
   * true if the user can add concerts
   */
  get canAddConcerts() {
    return this.isMemberOfOrAdmin("AddConcerts");
  }

  /**
   * true if the user can update existing concerts
   */
  get canUpdateConcerts() {
    return this.isMemberOfOrAdmin("UpdateConcerts");
  }

  /**
   * true if the user can delete concerts
   */
  get canDeleteConcerts() {
    return this.isMemberOfOrAdmin("DeleteConcerts");
  }

  /**
   * true if the user can manage setlists and songs
   */
  get canManageSetlists() {
    return this.isMemberOfOrAdmin("ManageSetlists");
  }

  /**
   * true if the user can manage users
   */
  get canManageUsers() {
    return this.isMemberOfOrAdmin("ManageUsers");
  }

  /**
   * true if the user can manage locations like countries, cities or venues
   */
  get canManageLocations() {
    return this.isMemberOfOrAdmin("ManageLocations");
  }

  /**
   * true if the user can access the beta of the setlist game "Guess the Set"
   */
  get canAccessGuessTheSetBeta() {
    return this.isMemberOfOrAdmin("GuessTheSetBeta");
  }
}
