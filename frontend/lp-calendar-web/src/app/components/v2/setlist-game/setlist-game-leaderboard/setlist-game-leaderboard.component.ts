import { Component, input } from '@angular/core';
import { TableModule } from 'primeng/table';
import { Tooltip } from 'primeng/tooltip';
import { RouterLink } from '@angular/router';
import { SetlistGuessLeaderboardEntryDto } from '../../../../modules/lpshows-api/v3';

/**
 * Displays a setlist game leaderboard as a table.
 * The data is provided by the parent, so it can be used for tour and concert leaderboards.
 */
@Component({
  imports: [TableModule, Tooltip, RouterLink],
  selector: 'app-setlist-game-leaderboard',
  styleUrl: './setlist-game-leaderboard.component.css',
  templateUrl: './setlist-game-leaderboard.component.html',
})
export class SetlistGameLeaderboardComponent {
  /** Leaderboard entries, already ranked by the server. */
  readonly entries = input<SetlistGuessLeaderboardEntryDto[]>([]);

  /** True while the parent is loading the entries. */
  readonly loading = input(false);
}
