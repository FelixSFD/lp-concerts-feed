import { ResolveFn } from '@angular/router';
import { inject } from '@angular/core';
import { catchError, of } from 'rxjs';
import { ProblemDetailsDto, TourDto } from '../modules/lpshows-api/v3';
import { ToursService } from '../services/tours.service';
import { getUseCacheFromRouteData } from '../helper/cache-parameter-helper';

export const tourResolver: ResolveFn<TourDto | ProblemDetailsDto> = (route) => {
  const toursService = inject(ToursService);
  const tourId = route.paramMap.get('tourId')!;
  return toursService.getTour(tourId, getUseCacheFromRouteData(route.data)).pipe(
    catchError((err) => {
      let errorResponse: ProblemDetailsDto = err as ProblemDetailsDto;
      console.error('Failed to load tour:', errorResponse);
      return of(errorResponse);
    }),
  );
};
