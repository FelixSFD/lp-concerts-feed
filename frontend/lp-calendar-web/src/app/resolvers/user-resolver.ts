import {ResolveFn} from '@angular/router';
import {inject} from '@angular/core';
import { ProblemDetailsDto, PublicUserDto } from '../modules/lpshows-api/v3';
import { UsersService } from '../services/users.service';

export const publicUserResolver: ResolveFn<PublicUserDto | ProblemDetailsDto> = async (route) => {
  try {
    const usersService = inject(UsersService);
    let userId = route.paramMap.get('userId')!;
    if (userId == "me") {
      console.debug("Loading current user");
      const currentUser = await usersService.getCurrentUser();
      userId = currentUser.id;
      console.debug("Loaded current user ID:", userId);
    }

    return await usersService.getPublicProfileById(userId);
  } catch (err) {
    let errorResponse = err as ProblemDetailsDto;
    console.error('Failed to load public user:', errorResponse);
    return errorResponse;
  }
};
