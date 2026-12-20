import {ResolveFn} from '@angular/router';
import {inject} from '@angular/core';
import {catchError, of} from 'rxjs';
import {AlbumsService} from '../services/music/albums.service';
import { AlbumDto, ProblemDetailsDto } from '../modules/lpshows-api/v3';

export const albumResolver: ResolveFn<AlbumDto | ProblemDetailsDto> = (route) => {
  const albumsService = inject(AlbumsService);
  const albumId = route.paramMap.get('id')!;
  return albumsService.getAlbum(Number(albumId), false).pipe(
    catchError((err) => {
      let errorResponse: ProblemDetailsDto = err as ProblemDetailsDto;
      console.error('Failed to load album:', errorResponse);
      return of(errorResponse);
    }),
  );
};
