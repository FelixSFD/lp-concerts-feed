import {ResolveFn} from '@angular/router';
import {inject} from '@angular/core';
import {catchError, of} from 'rxjs';
import { CountryDto, ProblemDetailsDto } from '../modules/lpshows-api/v3';
import { LocationsService } from '../services/locations.service';
import { getUseCacheFromRouteData } from '../helper/cache-parameter-helper';

export const countryResolver: ResolveFn<CountryDto | ProblemDetailsDto> = (route) => {
  const locService = inject(LocationsService);
  const countryCode = route.paramMap.get('countryCode')!;
  return locService.getCountry(countryCode, getUseCacheFromRouteData(route.data)).pipe(
    catchError((err) => {
      let errorResponse: ProblemDetailsDto = err as ProblemDetailsDto;
      console.error('Failed to load country:', errorResponse);
      return of(errorResponse);
    }),
  );
};
