import { Component, computed, effect, inject, OnInit, resource, signal } from '@angular/core';
import { Card } from 'primeng/card';
import { SetlistGameService } from '../../../../services/setlist-game.service';
import { ProblemDetailsToastService } from '../../../../services/problem-details-toast.service';
import {
  ConcertDetailsDto,
  ProblemDetailsDto,
  SetlistGameStatusDto,
  SetlistGuessLeaderboardEntryDto
} from '../../../../modules/lpshows-api/v3';
import { Tag } from 'primeng/tag';
import { DatePipe, NgTemplateOutlet } from '@angular/common';
import { HeroCountdownComponent } from '../../hero-countdown/hero-countdown.component';
import { DateTime } from 'luxon';
import { ButtonDirective } from 'primeng/button';
import { RouterLink } from '@angular/router';
import { SetlistGameLeaderboardComponent } from '../setlist-game-leaderboard/setlist-game-leaderboard.component';
import { ToursService } from '../../../../services/tours.service';
import { firstValueFrom } from 'rxjs';
import { ConcertsService } from '../../../../services/concerts.service';

@Component({
  imports: [
    Card,
    Tag,
    NgTemplateOutlet,
    HeroCountdownComponent,
    ButtonDirective,
    RouterLink,
    SetlistGameLeaderboardComponent,
    DatePipe
  ],
  selector: 'app-setlist-game-overview',
  styleUrl: './setlist-game-overview.component.css',
  templateUrl: './setlist-game-overview.component.html',
})
export class SetlistGameOverviewComponent implements OnInit {
  private gameService = inject(SetlistGameService);
  private readonly toursService = inject(ToursService);
  private readonly concertsService = inject(ConcertsService);
  private problemDetailsToastService = inject(ProblemDetailsToastService);

  protected isLoadingStatus = signal(false);
  protected isLoadingTourLeaderboard = signal(false);
  protected isLoadingConcertLeaderboard = signal(false);

  protected leaderboardEntries = signal<SetlistGuessLeaderboardEntryDto[]>([]);
  protected nextConcertDetails = signal<ConcertDetailsDto | null>(null);
  protected gameStatus = signal<GameGuessStatusEnum | null>(null);
  protected nextDeadlineDateTime = signal<DateTime | null>(null);

  protected idOfConcertAfterNext = resource({
    params: () => this.nextConcertDetails()?.id,
    loader: async ({params: nextConcertId}) => {
      if (!nextConcertId) {
        return null;
      }

      const adjacent = await this.toursService.getAdjacentConcerts(nextConcertId);
      return adjacent.next ?? null;
    }
  });

  protected currentTour = computed(() => this.previousConcertDetails.value()?.tour ?? null);
  /** Concert before the next one. Reloads whenever the next concert changes. */
  protected previousConcertDetails = resource({
    loader: async () => {
      console.debug('loading most recent concert');
      const recentConcerts = await this.concertsService.getRecent(1);
      return recentConcerts.pop() ?? null;
    }
  });

  protected previousConcertLeaderboardEntries = resource({
    params: () => this.previousConcertDetails.value(),
    loader: async ({params: previousConcert}) => {
      const previousId = previousConcert?.id;
      console.debug('load leaderboard for previousId', previousId);
      if (!previousId) {
        return [];
      }

      this.isLoadingConcertLeaderboard.set(true);
      try {
        const leaderboard = await this.gameService.getSetlistGameConcertLeaderboard(previousId);
        return leaderboard.users;
      } catch (e) {
        let errorResponse: ProblemDetailsDto = e as ProblemDetailsDto;
        this.problemDetailsToastService.showError(errorResponse, 'Failed to load previous concert leaderboard');
        return [];
      } finally {
        this.isLoadingConcertLeaderboard.set(false);
      }
    },
  });

  private concertDetailsChangedEffect = effect(() => {
    const nextConcert = this.nextConcertDetails();
    if (nextConcert?.postedStartTime) {
      this.nextDeadlineDateTime.set(DateTime.fromISO(nextConcert.postedStartTime));
    } else {
      this.nextDeadlineDateTime.set(null);
    }
  });

  private currentTourChangedEffect = effect(() => {
    const tour = this.currentTour();
    if (tour) {
      this.loadTourLeaderboard(tour.id).then();
    } else {
      this.leaderboardEntries.set([]);
    }
  });

  ngOnInit(): void {
    this.loadSetlistGameStatus().then();
  }


  protected openConcertDetailsPage(id: string) {
    if (id) {
      window.open(`/concerts/${id}`, '_blank');
    }
  }

  private async loadSetlistGameStatus() {
    this.isLoadingStatus.set(true);
    try {
      const gameStatus = await this.gameService.getSetlistGameStatus();
      console.debug("Loaded setlist game status:", gameStatus);
      this.nextConcertDetails.set(gameStatus.nextConcert ?? null);
      this.gameStatus.set(SetlistGameOverviewComponent.getGameGuessStatusEnumFromDto(gameStatus.status));
    } catch (e) {
      let errorResponse: ProblemDetailsDto = e as ProblemDetailsDto;
      this.problemDetailsToastService.showError(errorResponse, 'Failed to load setlist game status');
    } finally {
      this.isLoadingStatus.set(false);
    }
  }

  /**
   * Loads the concert which took place before the given one.
   * @param nextConcertId ID of the concert whose predecessor should be loaded.
   * @returns The previous concert, or null if there is none or loading failed.
   */
  private async loadPreviousConcert(nextConcertId: string): Promise<ConcertDetailsDto | null> {
    try {
      const adjacent = await this.toursService.getAdjacentConcerts(nextConcertId);
      if (!adjacent.previous) {
        return null;
      }

      return await firstValueFrom(this.toursService.getConcertById(adjacent.previous));
    } catch (e) {
      this.problemDetailsToastService.showError(e as ProblemDetailsDto, 'Failed to load the previous concert');
      return null;
    }
  }

  private async loadTourLeaderboard(tourId: string) {
    this.isLoadingTourLeaderboard.set(true);
    try {
      const leaderboard = await this.gameService.getSetlistGameTourLeaderboard(tourId);
      this.leaderboardEntries.set(leaderboard.users);
    } catch (e) {
      let errorResponse: ProblemDetailsDto = e as ProblemDetailsDto;
      this.problemDetailsToastService.showError(errorResponse, 'Failed to load setlist game leaderboard');
    } finally {
      this.isLoadingTourLeaderboard.set(false);
    }
  }


  /**
   * Maps the DTO status to the internal enum representation.
   * This is done to avoid exposing the DTO directly to the component template.
   * @param dto The DTO status to map.
   * @returns The corresponding internal enum value, or null if the DTO status is unknown.
   * @private
   */
  private static getGameGuessStatusEnumFromDto(dto: SetlistGameStatusDto.StatusEnum | null): GameGuessStatusEnum | null {
    if (!dto) {
      return null;
    }

    switch (dto) {
      case SetlistGameStatusDto.StatusEnum.GuessesOpen:
        return GameGuessStatusEnum.guessesOpen;
      case SetlistGameStatusDto.StatusEnum.GuessesClosed:
        return GameGuessStatusEnum.guessesClosed;
      case SetlistGameStatusDto.StatusEnum.ResultsAvailable:
        return GameGuessStatusEnum.resultsAvailable;
      case SetlistGameStatusDto.StatusEnum.NoUpcomingConcert:
        return GameGuessStatusEnum.noUpcomingConcerts;
      default:
        console.warn('Unknown game guess status:', dto);
        return null;
    }
  }

  protected readonly GameGuessStatusEnum = GameGuessStatusEnum;
  protected readonly DateTime = DateTime;
}


/**
 * Represents the current general status of the setlist game.
 */
enum GameGuessStatusEnum {
  guessesOpen,
  guessesClosed,
  resultsAvailable,
  noUpcomingConcerts,
}
