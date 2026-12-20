import {ResolveFn} from '@angular/router';
import {inject} from '@angular/core';
import {catchError, of} from 'rxjs';
import { CityWithCountryDto, ProblemDetailsDto } from '../modules/lpshows-api/v3';
import { LocationsService } from '../services/locations.service';
import { getUseCacheFromRouteData } from '../helper/cache-parameter-helper';

export const cityResolver: ResolveFn<CityWithCountryDto | ProblemDetailsDto> = (route) => {
  const locService = inject(LocationsService);
  const countryCode = route.paramMap.get('countryCode')!;
  const cityId = Number(route.paramMap.get('cityId')!);
  return locService.getCity(countryCode, cityId, getUseCacheFromRouteData(route.data)).pipe(
    catchError((err) => {
      let errorResponse: ProblemDetailsDto = err as ProblemDetailsDto;
      console.error('Failed to load city:', errorResponse);
      return of(errorResponse);
    }),
  );
};
