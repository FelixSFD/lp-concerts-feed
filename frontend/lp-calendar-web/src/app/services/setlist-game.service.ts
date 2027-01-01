import { inject, Service } from '@angular/core';
import {
  SetlistGuessesApi,
  SetlistGuessItemDto,
  SetlistGuessItemTypeDto,
  SetlistsApi
} from '../modules/lpshows-api/v3';
import { environment } from '../../environments/environment';
import { addAuthentication } from '../auth/auth.config';
import { firstValueFrom } from 'rxjs';
import { Setlist } from '../data/setlists/setlist';
import { getRequestIdParameter } from '../helper/cache-parameter-helper';

@Service()
export class SetlistGameService {
  private gameApi = inject(SetlistGuessesApi);
  private setlistApi = inject(SetlistsApi);

  constructor() {
    this.gameApi.configuration.basePath = environment.apiBaseUrl;
    this.setlistApi.configuration.basePath = environment.apiBaseUrl;
    addAuthentication(this.gameApi);
    addAuthentication(this.setlistApi);
  }

  /**
   * Removes the main setlist status from the setlist. The concert will then have no main setlist.
   * @param setlistId The ID of the setlist to set as the main setlist.
   * @param concertId The ID of the concert for which to set the main setlist.
   */
  async SetMainSetlistForConcert(setlistId: number, concertId: string){
    await firstValueFrom(this.gameApi.putEvaluationSetlist(concertId, { setlistId: setlistId }));
  }

  /**
   * Removes the main setlist status from the setlist. The concert will then have no main setlist.
   * @param concertId The ID of the concert for which to unset the main setlist.
   */
  async UnsetMainSetlist(concertId: string){
    await firstValueFrom(this.gameApi.deleteEvaluationSetlist(concertId));
  }

  /**
   * Checks if the given setlist is the main setlist for the concert.
   * @param setlistId The ID of the setlist to set as the main setlist.
   * @param concertId The ID of the concert
   */
  async IsMainSetlistForConcert(setlistId: number, concertId: string){
    const foundSetlistId = await this.GetMainSetlistIdForConcert(concertId);
    return foundSetlistId === setlistId;
  }

  /**
   * Returns the main setlist for the concert, or null if there is no main setlist.
   * @param concertId The ID of the concert
   */
  async GetMainSetlistForConcert(concertId: string){
    const setlistId = await this.GetMainSetlistIdForConcert(concertId);
    if (setlistId > 0) {
      let setlistDto = await firstValueFrom(this.setlistApi.getCompleteSetlist(setlistId));
      return Setlist.fromDto(setlistDto);
    } else {
      return null;
    }
  }

  /**
   * Returns the ID of the main setlist for the concert, or null if there is no main setlist.
   * @param concertId The ID of the concert
   */
  async GetMainSetlistIdForConcert(concertId: string){
    const response = await firstValueFrom(this.gameApi.getEvaluationSetlist(concertId));
    return response.setlistId ?? null;
  }

  /**
   * Triggers the job that calculates the game results for the given concert.
   * @param concertId The ID of the concert for which to trigger the game result evaluation.
   */
  async TriggerGameResultEvaluationForConcert(concertId: string){
    await firstValueFrom(this.gameApi.triggerCalculationForConcertAsync(concertId));
  }

  /**
   * Returns the current status of the setlist game including the next deadline
   * @param cached true if cached data should be used, false if fresh data should be fetched from the server
   */
  async getSetlistGameStatus(cached: boolean = true) {
    return await firstValueFrom(this.gameApi.getGameStatus(getRequestIdParameter(cached)));
  }

  /**
   * Returns the leaderboard for the given tour.
   * @param tourId The ID of the tour for which to retrieve the leaderboard.
   * @param cached true if cached data should be used, false if fresh data should be fetched from the server
   * @returns A promise that resolves to the leaderboard data for the specified tour.
   */
  async getSetlistGameTourLeaderboard(tourId: string, cached: boolean = true) {
    return await firstValueFrom(this.gameApi.getLeaderboardForTour(tourId, getRequestIdParameter(cached)));
  }

  /**
   * Returns the leaderboard for the given concert.
   * @param concertId The ID of the concert for which to retrieve the leaderboard.
   * @param cached true if cached data should be used, false if fresh data should be fetched from the server
   * @returns A promise that resolves to the leaderboard data for the specified concert.
   */
  async getSetlistGameConcertLeaderboard(concertId: string, cached: boolean = true) {
    return await firstValueFrom(this.gameApi.getLeaderboardForConcert(concertId, getRequestIdParameter(cached)));
  }

  /**
   * Saves the user's guess for the given concert.
   * @param concertId The ID of the concert for which to save the guess.
   * @param guesses The list of guesses to save.
   * Each guess must have an ID and a type (song, variant, mashup, or empty).
   * @throws Error if any guess does not have an ID or type.
   * @throws Error if the API call fails.
   * @returns A promise that resolves when the guess has been saved successfully.
   */
  async saveUsersGuess(concertId: string, guesses: SetlistGuessItem[]) {
    await firstValueFrom(this.gameApi.putMySetlistGuess(concertId, { entries: guesses.map(guess => SetlistGameService.getGuessItemDto(guess)) }));
  }

  /**
   * Returns the user's guess for the given concert.
   * @param concertId The ID of the concert for which to retrieve the guess.
   */
  async getUsersGuess(concertId: string): Promise<SetlistGuessItem[]> {
    const response = await firstValueFrom(this.gameApi.getMySetlistGuess(concertId));
    return response.entries.map(entry => ({
      id: entry.id ?? undefined,
      type: SetlistGameService.getGuessTypeFromDto(entry.type)
    }));
  }


  private static getGuessItemDto(guess: SetlistGuessItem): SetlistGuessItemDto {
    return {
      id: guess.id!,
      type: SetlistGameService.getGuessTypeDto(guess.type),
    };
  }

  private static getGuessTypeDto(guess: GuessType): SetlistGuessItemTypeDto {
    switch (guess) {
      case GuessType.song:
        return SetlistGuessItemTypeDto.Song;
      case GuessType.songVariant:
        return SetlistGuessItemTypeDto.Variant;
      case GuessType.mashup:
        return SetlistGuessItemTypeDto.Mashup;
      case GuessType.empty:
        return SetlistGuessItemTypeDto.Empty;
      default:
        throw new Error(`Unknown guess type: ${guess}`);
    }
  }

  private static getGuessTypeFromDto(dto: SetlistGuessItemTypeDto): GuessType {
    switch (dto) {
      case SetlistGuessItemTypeDto.Song:
        return GuessType.song;
      case SetlistGuessItemTypeDto.Variant:
        return GuessType.songVariant;
      case SetlistGuessItemTypeDto.Mashup:
        return GuessType.mashup;
      case SetlistGuessItemTypeDto.Empty:
        return GuessType.empty;
      default:
        throw new Error(`Unknown guess type DTO: ${dto}`);
    }
  }
}


export class SetlistGuessItem {
  id: number | undefined;
  type!: GuessType;
}

export enum GuessType {
  empty,
  song,
  songVariant,
  mashup,
}
