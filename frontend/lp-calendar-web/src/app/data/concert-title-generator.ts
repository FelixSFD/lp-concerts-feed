/// Class to generate titles based on concert data
import {ConcertDetailsDto} from '../modules/lpshows-api/v3';

export class ConcertTitleGenerator {
  public static getTitleFor(concert: ConcertDetailsDto): string {
    if (concert.customTitle) {
      return concert.customTitle;
    }

    if ('tour' in concert && concert.tour?.name) {
      const city = concert.venue?.city?.name ?? '';
      return concert.tour.name + ": " + city;
    }
    const city = 'city' in concert && typeof concert.city === 'string'
      ? concert.city
      : ('venue' in concert && typeof concert.venue === 'object' && concert.venue !== null ? concert.venue.city?.name : '');
    return "Linkin Park Concert: " + (city ?? '');
  }
}
