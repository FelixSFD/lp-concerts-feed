import { ActivatedRouteSnapshot, CanActivateFn, Router, RouterStateSnapshot, Routes } from '@angular/router';
import {inject} from '@angular/core';
import {AuthService} from './auth/auth.service';
import { map, Observable } from 'rxjs';
import { concertResolver } from './resolvers/legacy-concert-resolver';
import { publicUserResolver } from './resolvers/user-resolver';
import {albumResolver} from './resolvers/album-resolver';
import {songResolver} from './resolvers/song-resolver';
import { countryResolver } from './resolvers/country-resolver';
import { cityResolver } from './resolvers/city-resolver';
import { venueDetailsResolver, venueResolver } from './resolvers/venue-resolver';
import { tourResolver } from './resolvers/tour-resolver';
import { setlistsForConcertResolver } from './resolvers/setlist-resolver';

let baseTitle = "LP Concerts - ";

const redirect403 = (router: Router) => {
  console.info("Redirecting to access-denied page due to insufficient permissions.");
  return router.createUrlTree(['/access-denied']);
}

const handleAuthResult = (isAuthenticated: Observable<boolean>, router: Router) => {
  return isAuthenticated.pipe(map(a => {
    if (a) {
      return true;
    } else {
      return redirect403(router);
    }}));
}

export const authGuard: CanActivateFn = (
  route: ActivatedRouteSnapshot,
  state: RouterStateSnapshot,
) => {
  const authService = inject(AuthService);
  const router = inject(Router);
  return handleAuthResult(authService.isAuthenticated$, router);
};

export const adminGuard: CanActivateFn = (
  route: ActivatedRouteSnapshot,
  state: RouterStateSnapshot,
) => {
  const authService = inject(AuthService);
  const router = inject(Router);
  return handleAuthResult(authService.currentUserGroups.pipe(map(groups => groups.some(g => g == "Admin"))), router);
};

export const manageUsersGuard: CanActivateFn = (
  route: ActivatedRouteSnapshot,
  state: RouterStateSnapshot,
) => {
  const authService = inject(AuthService);
  const router = inject(Router);
  return handleAuthResult(authService.canManageUsers, router);
};

export const addConcertsGuard: CanActivateFn = (
  route: ActivatedRouteSnapshot,
  state: RouterStateSnapshot,
) => {
  const authService = inject(AuthService);
  const router = inject(Router);
  return handleAuthResult(authService.currentUserGroups.pipe(map(groups => groups.some(g => g == "AddConcerts" || g == "Admin"))), router);
};

export const updateConcertsGuard: CanActivateFn = (
  route: ActivatedRouteSnapshot,
  state: RouterStateSnapshot,
) => {
  const authService = inject(AuthService);
  const router = inject(Router);
  return handleAuthResult(authService.currentUserGroups.pipe(map(groups => groups.some(g => g == "UpdateConcerts" || g == "Admin"))), router);
};

export const manageSetlistsGuard: CanActivateFn = (
  route: ActivatedRouteSnapshot,
  state: RouterStateSnapshot,
) => {
  const authService = inject(AuthService);
  const router = inject(Router);
  return handleAuthResult(authService.canManageSetlists, router);
};

export const manageLocationsGuard: CanActivateFn = (
  route: ActivatedRouteSnapshot,
  state: RouterStateSnapshot,
) => {
  const authService = inject(AuthService);
  const router = inject(Router);
  return handleAuthResult(authService.canManageLocations, router);
};

export const guessTheSetBetaGuard: CanActivateFn = (
  route: ActivatedRouteSnapshot,
  state: RouterStateSnapshot,
) => {
  const authService = inject(AuthService);
  const router = inject(Router);
  return handleAuthResult(authService.currentUserGroups.pipe(map(groups => groups.some(g => g == "Admin" || g == "GuessTheSetBeta"))), router);
};

export const routes: Routes = [
  {
    path: 'home',
    redirectTo: '',
  },
  {
    path: '',
    loadComponent: () =>
      import("./components/v2/home-page/home-page.component").then(m => m.HomePageComponent),
    title: baseTitle + 'Overview',
    data: {
      breadcrumb: 'Home',
    },
  },
  {
    path: 'privacy',
    loadComponent: () =>
      import("./components/v2/privacy-policy-page/privacy-policy-page.component").then(m => m.PrivacyPolicyPageComponent),
    title: baseTitle + 'Privacy Policy'
  },
  {
    path: 'imprint-page',
    loadComponent: () =>
      import("./components/v2/imprint-page/imprint-page.component").then(m => m.ImprintPageComponent),
    title: baseTitle + 'Imprint'
  },
  {
    path: 'profile',
    loadComponent: () =>
      import("./components/v2/user-profile/edit-user-profile-page.component").then(m => m.EditUserProfilePageComponent),
    title: baseTitle + 'Edit User Profile',
    canActivate: [authGuard],
  },
  {
    path: 'calendar-subscriptions',
    loadComponent: () =>
      import('./components/v2/calendar-subscriptions/calendar-subscriptions-page.component').then(m => m.CalendarSubscriptionsPageComponent),
    title: baseTitle + 'Calendar subscriptions',
    data: { breadcrumb: 'Calendar subscriptions' },
  },
  {
    path: 'calendar-subscriptions/:subscriptionId',
    loadComponent: () =>
      import('./components/v2/calendar-subscriptions/calendar-subscription-page.component').then(m => m.CalendarSubscriptionPageComponent),
    title: baseTitle + 'Manage calendar subscription',
  },
  {
    path: 'users/:userId',
    loadComponent: () =>
      import("./components/v2/user-profile/user-profile-page/user-profile-page.component").then(m => m.UserProfilePageComponent),
    title: baseTitle + 'User Profile',
    resolve: {
      user: publicUserResolver,
    },
  },
  {
    path: 'concerts',
    data: {
      breadcrumb: 'Concerts',
    },
    children: [
      {
        path: '',
        loadComponent: () =>
          import("./components/v2/concert-list/concert-list.component").then(m => m.ConcertListComponent),
        title: baseTitle + 'List',
      },
      {
        path: 'import',
        loadComponent: () =>
          import("./components/v2/admin/setlists/linkinpedia-concert-importer-page/linkinpedia-concert-importer-page.component").then(m => m.LinkinpediaConcertImporterPageComponent),
        title: baseTitle + 'Import concert',
        canActivate: [authGuard, addConcertsGuard, manageSetlistsGuard],
        data: {
          breadcrumb: 'Create from Linkinpedia',
        },
      },
      {
        path: ':id',
        data: {
          breadcrumb: 'Concert Details',
        },
        resolve: {
          concert: concertResolver,
          setlists: setlistsForConcertResolver,
        },
        children: [
          {
            path: '',
            loadComponent: () =>
              import("./components/v2/concert-details-page/concert-details-page.component").then(m => m.ConcertDetailsPageComponent),
            title: baseTitle + 'Details',
            data: {
              breadcrumb: 'Concert Details',
            },
          },
          {
            path: 'import',
            loadComponent: () =>
              import("./components/v2/admin/setlists/linkinpedia-concert-importer-page/linkinpedia-concert-importer-page.component").then(m => m.LinkinpediaConcertImporterPageComponent),
            title: baseTitle + 'Import concert',
            canActivate: [authGuard, addConcertsGuard, manageSetlistsGuard],
            data: {
              breadcrumb: 'Import from Linkinpedia',
            },
          },
        ],
      },
    ]
  },
  {
    path: 'map',
    loadComponent: () =>
      import("./components/v2/tour-map-page/tour-map-page.component").then(m => m.TourMapPageComponent),
    title: baseTitle + 'Map',
    data: {
      breadcrumb: 'Map',
    },
  },
  {
    path: 'about',
    loadComponent: () =>
      import("./components/v2/about-page/about-page.component").then(m => m.AboutPageComponent),
    title: baseTitle + 'About',
    data: {
      breadcrumb: 'About',
    },
  },
  {
    path: 'users',
    data: {
      breadcrumb: 'Users',
    },
    canActivate: [authGuard, manageUsersGuard],
    children: [
      {
        path: '',
        loadComponent: () =>
          import("./components/v2/admin/users/manage-users-page/manage-users-page.component").then(m => m.ManageUsersPageComponent),
        title: baseTitle + 'Manage users',
        data: {
          breadcrumb: 'Users',
        },
      },
      {
        path: ':id/edit',
        loadComponent: () =>
          import("./components/v2/admin/users/edit-user/edit-user-page.component").then(m => m.EditUserPageComponent),
        title: baseTitle + 'Edit user',
        canActivate: [authGuard, manageUsersGuard],
        data: {
          breadcrumb: 'Edit',
        },
      },
    ],
  },
  {
    path: 'guess-the-set',
    loadComponent: () =>
      import("./components/v2/setlist-game/setlist-game-wrapper/setlist-game-wrapper.component").then(m => m.SetlistGameWrapperComponent),
    title: baseTitle + 'Guess The Set',
    data: {
      breadcrumb: 'Guess The Set',
    },
    canActivate: [authGuard, guessTheSetBetaGuard],
    children: [
      {
        path: '',
        loadComponent: () =>
          import("./components/v2/setlist-game/setlist-game-overview/setlist-game-overview.component").then(m => m.SetlistGameOverviewComponent),
        title: baseTitle + 'Guess The Set - Overview',
        data: {
          breadcrumb: 'Guess The Set',
        },
      },
      {
        path: 'submit/:concertId',
        loadComponent: () =>
          import("./components/v2/setlist-game/submit-guess-page/submit-guess-page.component").then(m => m.SubmitGuessPageComponent),
        title: baseTitle + 'Guess The Set - Submit Guess',
        data: {
          breadcrumb: 'Submit Guess',
        },
        resolve: {
          concert: concertResolver,
        }
      },
    ]
  },
  {
    path: 'admin',
    loadComponent: () =>
      import("./components/v2/admin/setlist-admin-wrapper/setlist-admin-wrapper.component").then(m => m.SetlistAdminWrapperComponent),
    canActivateChild: [authGuard, manageSetlistsGuard],
    data: {
      noCache: true,
    },
    children: [
      {
        path: '',
        redirectTo: 'setlists',
        pathMatch: 'full',
      },
      {
        path: 'mashups',
        loadComponent: () =>
          import("./components/v2/admin/setlists/manage-mashups-page/manage-mashups-page.component").then(m => m.ManageMashupsPageComponent),
        title: baseTitle + 'Manage mashups',
        canActivate: [authGuard, manageSetlistsGuard],
      },
      {
        path: 'mashups/add',
        loadComponent: () =>
          import("./components/v2/admin/setlists/add-mashup-page/add-mashup-page.component").then(m => m.AddMashupPageComponent),
        title: baseTitle + 'Add mashup',
        canActivate: [authGuard, manageSetlistsGuard],
      },
      {
        path: 'mashups/:mashupId',
        loadComponent: () =>
          import("./components/v2/admin/setlists/edit-mashup-page/edit-mashup-page.component").then(m => m.EditMashupPageComponent),
        title: baseTitle + 'Edit mashup',
        canActivate: [authGuard, manageSetlistsGuard],
      },
      {
        path: 'setlists',
        loadComponent: () =>
          import("./components/v2/admin/setlists/manage-setlists-page/manage-setlists-page.component").then(m => m.ManageSetlistsPageComponent),
        title: baseTitle + 'Manage setlists',
        canActivate: [authGuard, manageSetlistsGuard],
      },
      {
        path: 'setlists/add',
        loadComponent: () =>
          import("./components/v2/admin/setlists/add-setlist-page/add-setlist-page.component").then(m => m.AddSetlistPageComponent),
        title: baseTitle + 'Create a new setlist',
        canActivate: [authGuard, manageSetlistsGuard],
      },
      {
        path: 'setlists/:setlistId',
        loadComponent: () =>
          import("./components/v2/admin/setlists/edit-setlist-page/edit-setlist-page.component").then(m => m.EditSetlistPageComponent),
        title: baseTitle + 'Edit setlist',
        canActivate: [authGuard, manageSetlistsGuard],
      },
      {
        path: 'setlists/add/:concertId',
        loadComponent: () =>
          import("./components/v2/admin/setlists/add-setlist-page/add-setlist-page.component").then(m => m.AddSetlistPageComponent),
        title: baseTitle + 'Create a new setlist',
        canActivate: [authGuard, manageSetlistsGuard],
      },
      {
        path: 'songs',
        loadComponent: () =>
          import("./components/v2/admin/setlists/manage-songs-page/manage-songs-page.component").then(m => m.ManageSongsPageComponent),
        title: baseTitle + 'Manage songs',
        canActivate: [authGuard, manageSetlistsGuard],
      },
      {
        path: 'songs/add',
        loadComponent: () =>
          import("./components/v2/admin/setlists/add-song-page/add-song-page.component").then(m => m.AddSongPageComponent),
        title: baseTitle + 'Add song',
        canActivate: [authGuard, manageSetlistsGuard],
      },
      {
        path: 'songs/:songId',
        loadComponent: () =>
          import("./components/v2/admin/setlists/edit-song-page/edit-song-page.component").then(m => m.EditSongPageComponent),
        title: baseTitle + 'Edit song',
        canActivate: [authGuard, manageSetlistsGuard],
        resolve: {
          song: songResolver,
        },
      },
      {
        path: 'albums',
        loadComponent: () =>
          import("./components/v2/admin/setlists/manage-albums-page/manage-albums-page.component").then(m => m.ManageAlbumsPageComponent),
        title: baseTitle + 'Manage albums',
        canActivate: [authGuard, manageSetlistsGuard],
      },
      {
        path: 'albums/add',
        loadComponent: () =>
          import("./components/v2/admin/setlists/add-album-page/add-album-page.component").then(m => m.AddAlbumPageComponent),
        title: baseTitle + 'Add album',
        canActivate: [authGuard, manageSetlistsGuard],
      },
      {
        path: 'albums/:id',
        loadComponent: () =>
          import("./components/v2/admin/setlists/edit-album-page/edit-album-page.component").then(m => m.EditAlbumPageComponent),
        title: baseTitle + 'Edit album',
        canActivate: [authGuard, manageSetlistsGuard],
        resolve: {
          album: albumResolver,
        },
      },
      {
        path: 'countries',
        loadComponent: () =>
          import("./components/v2/admin/locations/manage-countries-page/manage-countries-page.component").then(m => m.ManageCountriesPageComponent),
        title: baseTitle + 'Manage countries',
        canActivate: [authGuard, manageLocationsGuard],
      },
      {
        path: 'countries/add',
        loadComponent: () =>
          import("./components/v2/admin/locations/add-country-page/add-country-page.component").then(m => m.AddCountryPageComponent),
        title: baseTitle + 'Create country',
        canActivate: [authGuard, manageLocationsGuard],
      },
      {
        path: 'countries/:countryCode',
        loadComponent: () =>
          import("./components/v2/admin/locations/edit-country-page/edit-country-page.component").then(m => m.EditCountryPageComponent),
        title: baseTitle + 'Edit country',
        canActivate: [authGuard, manageSetlistsGuard],
        resolve: {
          country: countryResolver,
        },
      },
      {
        path: 'cities',
        loadComponent: () =>
          import("./components/v2/admin/locations/manage-cities-page/manage-cities-page.component").then(m => m.ManageCitiesPageComponent),
        title: baseTitle + 'Manage cities',
        canActivate: [authGuard, manageLocationsGuard],
      },
      {
        path: 'cities/add',
        loadComponent: () =>
          import("./components/v2/admin/locations/add-city-page/add-city-page.component").then(m => m.AddCityPageComponent),
        title: baseTitle + 'Create city',
        canActivate: [authGuard, manageLocationsGuard],
      },
      {
        path: 'countries/:countryCode/cities/:cityId',
        loadComponent: () =>
          import("./components/v2/admin/locations/edit-city-page/edit-city-page.component").then(m => m.EditCityPageComponent),
        title: baseTitle + 'Edit city',
        canActivate: [authGuard, manageLocationsGuard],
        resolve: {
          country: countryResolver,
          city: cityResolver
        },
      },
      {
        path: 'venues',
        loadComponent: () =>
          import("./components/v2/admin/locations/manage-venues-page/manage-venues-page.component").then(m => m.ManageVenuesPageComponent),
        title: baseTitle + 'Manage venues',
        canActivate: [authGuard, manageLocationsGuard],
      },
      {
        path: 'venues/add',
        loadComponent: () =>
          import("./components/v2/admin/locations/add-venue-page/add-venue-page.component").then(m => m.AddVenuePageComponent),
        title: baseTitle + 'Create venue',
        canActivate: [authGuard, manageLocationsGuard],
      },
      {
        path: 'venues/:venueId',
        loadComponent: () =>
          import("./components/v2/admin/locations/edit-venue-page/edit-venue-page.component").then(m => m.EditVenuePageComponent),
        title: baseTitle + 'Edit venue',
        canActivate: [authGuard, manageLocationsGuard],
        resolve: {
          venue: venueDetailsResolver
        },
      },
      {
        path: 'concerts',
        loadComponent: () =>
          import("./components/v2/admin/manage-concerts-page/manage-concerts-page.component").then(m => m.ManageConcertsPageComponent),
        title: baseTitle + 'Manage concerts',
        canActivate: [authGuard, updateConcertsGuard],
        data: {
          breadcrumb: 'Manage concerts',
        },
      },
      {
        path: 'concerts/add',
        loadComponent: () =>
          import("./components/v2/admin/concerts/add-concert-page/add-concert-page.component").then(m => m.AddConcertPageComponent),
        title: baseTitle + 'Add concert',
        canActivate: [authGuard, addConcertsGuard],
        data: {
          breadcrumb: 'Add concert',
        },
      },
      {
        path: 'concerts/:id',
        loadComponent: () =>
          import("./components/v2/admin/concerts/edit-concert-page/edit-concert-page.component").then(m => m.EditConcertPageComponent),
        title: baseTitle + 'Edit concert',
        canActivate: [authGuard, updateConcertsGuard],
        data: {
          breadcrumb: 'Edit concert',
          noCache: true,
        },
        resolve: {
          concert: concertResolver,
        },
      },
      {
        path: 'tours',
        loadComponent: () =>
          import("./components/v2/admin/tours/manage-tours-page/manage-tours-page.component").then(m => m.ManageToursPageComponent),
        title: baseTitle + 'Manage tours',
        canActivate: [authGuard, updateConcertsGuard],
        data: {
          breadcrumb: 'Manage tours',
        },
      },
      {
        path: 'tours/add',
        loadComponent: () =>
          import("./components/v2/admin/tours/add-tour-page/add-tour-page.component").then(m => m.AddTourPageComponent),
        title: baseTitle + 'Create tour',
        canActivate: [authGuard, updateConcertsGuard],
        data: {
          breadcrumb: 'Create tour',
        },
      },
      {
        path: 'tours/:tourId',
        loadComponent: () =>
          import("./components/v2/admin/tours/edit-tour-page/edit-tour-page.component").then(m => m.EditTourPageComponent),
        title: baseTitle + 'Edit tour',
        canActivate: [authGuard, updateConcertsGuard],
        resolve: {
          tour: tourResolver
        },
        data: {
          breadcrumb: 'Edit tour',
        },
      },
    ]
  },
  {
    path: 'app',
    loadComponent: () =>
      import("./components/v2/app-info-page/app-info-page.component").then(m => m.AppInfoPageComponent),
    title: baseTitle + 'iOS App',
    data: {
      breadcrumb: 'App'
    }
  },
  {
    path: 'access-denied',
    loadComponent: () =>
      import("./components/v2/access-denied-page/access-denied-page.component").then(m => m.AccessDeniedPageComponent),
  }
];
