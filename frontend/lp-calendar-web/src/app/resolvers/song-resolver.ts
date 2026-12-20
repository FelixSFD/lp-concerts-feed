import {ResolveFn} from '@angular/router';
import {inject} from '@angular/core';
import {catchError, of} from 'rxjs';
import {SongsService} from '../services/songs.service';
import { ProblemDetailsDto, SongDto } from '../modules/lpshows-api/v3';

export const songResolver: ResolveFn<SongDto | ProblemDetailsDto> = (route) => {
  const songsService = inject(SongsService);
  const songId = route.paramMap.get('songId')!;
  return songsService.getSong(Number(songId), false).pipe(
    catchError((err) => {
      let errorResponse: ProblemDetailsDto = err as ProblemDetailsDto;
      console.error('Failed to load song:', errorResponse);
      return of(errorResponse);
    }),
  );
};
