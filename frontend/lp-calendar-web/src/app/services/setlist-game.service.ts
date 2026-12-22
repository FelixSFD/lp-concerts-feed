import { inject, Service } from '@angular/core';
import { SetlistGuessesApi, SetlistsApi } from '../modules/lpshows-api/v3';
import { environment } from '../../environments/environment';
import { addAuthentication } from '../auth/auth.config';
import { firstValueFrom } from 'rxjs';
import { Setlist } from '../data/setlists/setlist';

@Service()
export class SetlistGameService {
  private guessApi = inject(SetlistGuessesApi);
  private setlistApi = inject(SetlistsApi);

  constructor() {
    this.guessApi.configuration.basePath = environment.apiBaseUrl;
    this.setlistApi.configuration.basePath = environment.apiBaseUrl;
    addAuthentication(this.guessApi);
    addAuthentication(this.setlistApi);
  }

  /**
   * Removes the main setlist status from the setlist. The concert will then have no main setlist.
   * @param setlistId The ID of the setlist to set as the main setlist.
   * @param concertId The ID of the concert for which to set the main setlist.
   */
  async SetMainSetlistForConcert(setlistId: number, concertId: string){
    await firstValueFrom(this.guessApi.putEvaluationSetlist(concertId, { setlistId: setlistId }));
  }

  /**
   * Removes the main setlist status from the setlist. The concert will then have no main setlist.
   * @param concertId The ID of the concert for which to unset the main setlist.
   */
  async UnsetMainSetlist(concertId: string){
    await firstValueFrom(this.guessApi.deleteEvaluationSetlist(concertId));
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
    const response = await firstValueFrom(this.guessApi.getEvaluationSetlist(concertId));
    return response.setlistId ?? null;
  }

  /**
   * Triggers the job that calculates the game results for the given concert.
   * @param concertId The ID of the concert for which to trigger the game result evaluation.
   */
  async TriggerGameResultEvaluationForConcert(concertId: string){
    await firstValueFrom(this.guessApi.triggerCalculationForConcertAsync(concertId));
  }
}
