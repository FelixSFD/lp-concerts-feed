import {ResolveFn} from '@angular/router';
import {inject} from '@angular/core';
import {catchError, of} from 'rxjs';
import { ConcertDetailsDto, ProblemDetailsDto } from '../modules/lpshows-api/v3';
import { ToursService } from '../services/tours.service';
import { getUseCacheFromRouteData } from '../helper/cache-parameter-helper';

export const concertResolver: ResolveFn<ConcertDetailsDto | ProblemDetailsDto> = (route) => {
  const toursService = inject(ToursService);
  const concertId = route.paramMap.get('id') ?? route.paramMap.get('concertId')!;
  return toursService.getConcertById(concertId, getUseCacheFromRouteData(route.data)).pipe(
    catchError((err) => {
      let errorResponse: ProblemDetailsDto = err as ProblemDetailsDto;
      console.error('Failed to load concert:', errorResponse);
      return of(errorResponse);
    }),
  );
};
