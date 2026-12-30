import { Component, inject, OnInit, signal } from '@angular/core';
import { Card } from 'primeng/card';
import { SongsService } from '../../../../services/songs.service';
import { ProblemDetailsDto, SongDto } from '../../../../modules/lpshows-api/v3';
import { firstValueFrom } from 'rxjs';
import { ProblemDetailsToastService } from '../../../../services/problem-details-toast.service';

@Component({
  imports: [
    Card
  ],
  selector: 'app-submit-guess-page',
  styleUrl: './submit-guess-page.component.css',
  templateUrl: './submit-guess-page.component.html',
})
export class SubmitGuessPageComponent implements OnInit {
  private songsService = inject(SongsService);
  private problemDetailsToastService = inject(ProblemDetailsToastService);

  protected isLoadingSongs = signal(false);
  protected availableSongs = signal<SongDto[]>([]);

  async ngOnInit(): Promise<void> {
    this.isLoadingSongs.set(true);
    try {
      let songs = await firstValueFrom(this.songsService.getAllSongs(true));
      this.availableSongs.set(songs);
    } catch (e) {
      console.error('Failed to load songs:', e);
      const problemDetails = e as ProblemDetailsDto;
      this.problemDetailsToastService.showError(problemDetails, "Failed to load songs");
    } finally {
      this.isLoadingSongs.set(false);
    }
  }
}
