import { inject, Service } from '@angular/core';
import { SetlistGuessesApi } from '../modules/lpshows-api/v3';
import { environment } from '../../environments/environment';
import { addAuthentication } from '../auth/auth.config';
import { firstValueFrom } from 'rxjs';

@Service()
export class SetlistGameService {
  private guessApi = inject(SetlistGuessesApi);

  constructor() {
    this.guessApi.configuration.basePath = environment.apiBaseUrl;
    addAuthentication(this.guessApi);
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
    const response = await firstValueFrom(this.guessApi.getEvaluationSetlist(concertId));
    return response.setlistId === setlistId;
  }

  /**
   * Triggers the job that calculates the game results for the given concert.
   * @param concertId The ID of the concert for which to trigger the game result evaluation.
   */
  async TriggerGameResultEvaluationForConcert(concertId: string){
    await firstValueFrom(this.guessApi.triggerCalculationForConcertAsync(concertId));
  }
}
