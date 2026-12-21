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
}
