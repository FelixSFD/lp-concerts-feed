import { afterNextRender, Component, computed, inject, Injector, OnInit, signal, viewChildren } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { CdkDrag, CdkDragDrop, CdkDragHandle, CdkDropList, moveItemInArray } from '@angular/cdk/drag-drop';
import { ButtonDirective } from 'primeng/button';
import { Card } from 'primeng/card';
import { Select } from 'primeng/select';
import { SongsService } from '../../../../services/songs.service';
import { ProblemDetailsDto, SongDto, SongMashupDto } from '../../../../modules/lpshows-api/v3';
import { firstValueFrom } from 'rxjs';
import { ProblemDetailsToastService } from '../../../../services/problem-details-toast.service';

/** Number of empty rows the user starts with (the expected length of a set) */
const INITIAL_ROW_COUNT = 24;

/** One position in the predicted setlist */
export interface PredictedSetlistRow {
  /** Client-side ID, which stays the same when the row is moved */
  rowId: number;
  /** ID of the predicted song, or `null` if the position is left empty */
  songId: number | null;
}

/**
 * Page where users submit their setlist prediction for a concert
 */
@Component({
  imports: [
    ButtonDirective,
    Card,
    CdkDrag,
    CdkDragHandle,
    CdkDropList,
    FormsModule,
    Select
  ],
  selector: 'app-submit-guess-page',
  styleUrl: './submit-guess-page.component.css',
  templateUrl: './submit-guess-page.component.html',
})
export class SubmitGuessPageComponent implements OnInit {
  private songsService = inject(SongsService);
  private problemDetailsToastService = inject(ProblemDetailsToastService);
  private injector = inject(Injector);
  private nextRowId = 0;
  private songSelects = viewChildren(Select);

  protected isLoadingSongs = signal(false);
  protected availableSongs = signal<SongDto[]>([]);
  protected availableSongMashups = signal<SongMashupDto[]>([]);
  protected sortedSongs = computed(() =>
    [...this.availableSongs()].sort((a, b) => (a.title ?? '').localeCompare(b.title ?? '')));

  /** The user's prediction in setlist order. Not sent to the server yet. */
  protected predictedSetlist = signal<PredictedSetlistRow[]>(
    Array.from({ length: INITIAL_ROW_COUNT }, () => this.createEmptyRow()));

  /** IDs of songs that are selected in more than one row */
  protected duplicateSongIds = computed(() => {
    const seen = new Set<number>();
    const duplicates = new Set<number>();
    for (const { songId } of this.predictedSetlist()) {
      if (songId === null) continue;
      if (seen.has(songId)) duplicates.add(songId);
      seen.add(songId);
    }
    return duplicates;
  });

  async ngOnInit(): Promise<void> {
    this.isLoadingSongs.set(true);
    try {
      let songsPromise = this.loadAvailableSongs();
      let mashupsPromise = this.loadAvailableSongMashups();
      this.availableSongs.set(await songsPromise);
      this.availableSongMashups.set(await mashupsPromise);
    } catch (e) {
      console.error('Failed to load songs:', e);
      const problemDetails = e as ProblemDetailsDto;
      this.problemDetailsToastService.showError(problemDetails, "Failed to load songs");
    } finally {
      this.isLoadingSongs.set(false);
    }
  }

  private async loadAvailableSongs() {
    return await firstValueFrom(this.songsService.getAllSongs(true));
  }

  private async loadAvailableSongMashups() {
    return await firstValueFrom(this.songsService.getAllMashups(true));
  }

  /**
   * Stores the song of a row. After picking a song, the select of the following row
   * is opened if that row is still empty, so users can enter songs in one go.
   */
  protected onSongChanged(index: number, songId: number | null): void {
    this.predictedSetlist.update(rows =>
      rows.map((row, i) => i === index ? { ...row, songId } : row));

    if (songId === null) return;

    if (index === this.predictedSetlist().length - 1) {
      this.addRow();
    }

    if (this.predictedSetlist()[index + 1].songId === null) {
      // The next row might have just been added, so wait until it is rendered
      afterNextRender(() => this.songSelects()[index + 1]?.show(true), { injector: this.injector });
    }
  }

  /**
   * Highlights the first match while filtering, so that Enter selects it
   */
  protected onSongFiltered(select: Select): void {
    select.focusedOptionIndex.set(select.visibleOptions().length > 0 ? 0 : -1);
  }

  /** Moves a row to the position where it was dropped */
  protected onRowDropped(event: CdkDragDrop<PredictedSetlistRow[]>): void {
    this.predictedSetlist.update(rows => {
      const reordered = [...rows];
      moveItemInArray(reordered, event.previousIndex, event.currentIndex);
      return reordered;
    });
  }

  /** Appends an empty row to the prediction */
  protected addRow(): void {
    this.predictedSetlist.update(rows => [...rows, this.createEmptyRow()]);
  }

  /** Removes a row from the prediction */
  protected removeRow(rowId: number): void {
    this.predictedSetlist.update(rows => rows.filter(row => row.rowId !== rowId));
  }

  private createEmptyRow(): PredictedSetlistRow {
    return { rowId: this.nextRowId++, songId: null };
  }
}
