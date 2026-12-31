import { afterNextRender, Component, computed, inject, Injector, OnInit, signal, viewChild, viewChildren } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { BreakpointObserver } from '@angular/cdk/layout';
import { map } from 'rxjs';
import { SongPickerDialogComponent } from '../song-picker-dialog/song-picker-dialog.component';
import { PredictedItem, SongOption, SongOptionGroup } from '../song-picker-dialog/song-option';
import { FormsModule } from '@angular/forms';
import { CdkDrag, CdkDragDrop, CdkDragHandle, CdkDropList, moveItemInArray } from '@angular/cdk/drag-drop';
import { ButtonDirective } from 'primeng/button';
import { Card } from 'primeng/card';
import { Select } from 'primeng/select';
import { SongsService } from '../../../../services/songs.service';
import {
  ConcertDetailsDto,
  ProblemDetailsDto,
  SongDto,
  SongMashupDto,
  SongVariantDto
} from '../../../../modules/lpshows-api/v3';
import { firstValueFrom } from 'rxjs';
import { ProblemDetailsToastService } from '../../../../services/problem-details-toast.service';
import { HeroCountdownComponent } from '../../hero-countdown/hero-countdown.component';
import { DateTime } from 'luxon';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { Message } from 'primeng/message';
import { DatePipe } from '@angular/common';
import { MessageService } from 'primeng/api';
import { GuessType, SetlistGameService, SetlistGuessItem } from '../../../../services/setlist-game.service';

/** Number of empty rows the user starts with (the expected length of a set) */
const INITIAL_ROW_COUNT = 24;

/** Screens on which the song select is replaced by the full screen song picker */
const SMALL_TOUCHSCREEN_QUERY = '(pointer: coarse) and (max-width: 767px), (pointer: coarse) and (max-height: 500px)';

/** One position in the predicted setlist */
export interface PredictedSetlistRow {
  /** Client-side ID, which stays the same when the row is moved */
  rowId: number;
  /** The predicted song or mashup, or `null` if the position is left empty */
  item: PredictedItem | null;
  /** Optional variant of the predicted song. Always `null` for mashups. */
  variantId: number | null;
}

const toOptionKey = (item: PredictedItem) => `${item.type}:${item.id}`;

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
    Select,
    HeroCountdownComponent,
    Message,
    RouterLink,
    DatePipe,
    SongPickerDialogComponent
  ],
  selector: 'app-submit-guess-page',
  styleUrl: './submit-guess-page.component.css',
  templateUrl: './submit-guess-page.component.html',
})
export class SubmitGuessPageComponent implements OnInit {
  private activatedRoute = inject(ActivatedRoute);
  private songsService = inject(SongsService);
  private gameService = inject(SetlistGameService);
  private problemDetailsToastService = inject(ProblemDetailsToastService);
  private messageService = inject(MessageService);
  private injector = inject(Injector);
  private nextRowId = 0;
  private songSelects = viewChildren<Select>('songSelect');
  private requestedVariants = new Set<number>();
  private songPicker = viewChild.required(SongPickerDialogComponent);
  /** Row which is currently edited in the song picker */
  private pickerIndex = 0;

  protected isSmallTouchscreen = toSignal(
    inject(BreakpointObserver).observe(SMALL_TOUCHSCREEN_QUERY).pipe(map(state => state.matches)),
    { requireSync: true });

  protected isSavingGuess = signal(false);

  protected isLoadingSongs = signal(false);
  protected availableSongs = signal<SongDto[]>([]);
  protected availableSongMashups = signal<SongMashupDto[]>([]);

  protected concertDetails = signal<ConcertDetailsDto | null>(null);

  /**
   * If available, the main stage time is returned. Otherwise, the posted start time is returned. If neither is available, `null` is returned.
   * @protected
   */
  protected concertComputedStartTime = computed(() => {
    const concert = this.concertDetails();
    const computedStartTime = concert?.mainStageTime ?? concert?.postedStartTime;
    return computedStartTime ? DateTime.fromISO(computedStartTime) : null;
  });
  protected nextDeadlineDateTime = computed(() => {
    const concert = this.concertDetails();
    const computedStartTime = concert?.mainStageTime ?? concert?.postedStartTime;
    const nextDeadlineDateTime = computedStartTime ? DateTime.fromISO(computedStartTime) : null;
    return nextDeadlineDateTime?.minus({ hours: 1 }) ?? null;
  });
  protected isAcceptingSubmissions = computed(() => {
    const deadline = this.nextDeadlineDateTime();
    return deadline !== null && deadline > DateTime.now();
  });


  /** Variants by song ID. Only contains songs which have been selected before. */
  protected variantsBySongId = signal<ReadonlyMap<number, SongVariantDto[]>>(new Map());

  /** Options of the song selects, grouped into songs and mashups */
  protected songOptionGroups = computed<SongOptionGroup[]>(() => {
    const byTitle = (a: SongOption, b: SongOption) => a.title.localeCompare(b.title);

    const songs = this.availableSongs().map((song): SongOption => ({
      key: toOptionKey({ type: 'song', id: song.id! }),
      type: 'song',
      id: song.id!,
      title: song.title ?? '',
      acronym: song.acronym,
      albumTitle: song.album?.title,
      songIds: [song.id!]
    }));

    const mashups = this.availableSongMashups().map((mashup): SongOption => ({
      key: toOptionKey({ type: 'mashup', id: mashup.id! }),
      type: 'mashup',
      id: mashup.id!,
      title: mashup.title ?? '',
      // Line breaks prevent matches spanning two songs
      searchText: (mashup.songs ?? []).flatMap(song => [song.title, song.acronym]).filter(Boolean).join('\n'),
      subtitle: (mashup.songs ?? []).map(song => song.title).join(' / '),
      songIds: (mashup.songs ?? []).map(song => song.id!)
    }));

    return [
      { label: 'Songs', items: songs.sort(byTitle) },
      { label: 'Mashups', items: mashups.sort(byTitle) }
    ];
  });

  protected optionsByKey = computed(() =>
    new Map(this.songOptionGroups().flatMap(group => group.items).map(option => [option.key, option])));

  /** The user's prediction in setlist order. Not sent to the server yet. */
  protected predictedSetlist = signal<PredictedSetlistRow[]>(
    Array.from({ length: INITIAL_ROW_COUNT }, () => this.createEmptyRow()));

  /** IDs of rows containing a song which is also in another row, directly, as variant or in a mashup */
  protected duplicateRowIds = computed(() => {
    const rowIdsBySongId = new Map<number, Set<number>>();
    for (const { rowId, item } of this.predictedSetlist()) {
      if (item === null) continue;
      for (const songId of this.optionsByKey().get(toOptionKey(item))?.songIds ?? []) {
        rowIdsBySongId.set(songId, (rowIdsBySongId.get(songId) ?? new Set()).add(rowId));
      }
    }
    return new Set([...rowIdsBySongId.values()].filter(ids => ids.size > 1).flatMap(ids => [...ids]));
  });

  async ngOnInit(): Promise<void> {
    this.activatedRoute.data.subscribe(routeData => {
      const concertRouteData = routeData['concert'] as ConcertDetailsDto | undefined;
      if (concertRouteData) {
        this.concertDetails.set(concertRouteData);
      }
    });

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

    this.loadCurrentUsersGuess().then();
  }

  private async loadAvailableSongs() {
    return await firstValueFrom(this.songsService.getAllSongs(true));
  }

  private async loadAvailableSongMashups() {
    return await firstValueFrom(this.songsService.getAllMashups(true));
  }

  private async loadCurrentUsersGuess() {
    const concertId = this.concertDetails()?.id;
    if (!concertId) {
      console.warn('Cannot load user guess: Concert ID is missing');
      return;
    }

    try {
      const guessItems = await this.gameService.getUsersGuess(concertId);
      this.predictedSetlist.set(guessItems.map((item, index) => SubmitGuessPageComponent.getRowFromGuessItem(item, index)));
      this.nextRowId = guessItems.length;
    } catch (e) {
      const problemDetails = e as ProblemDetailsDto;
      if (problemDetails.status === 404) {
        // No guess has been submitted yet, so this is not an error
        return;
      }

      console.error('Failed to load user guess:', e);

      this.problemDetailsToastService.showError(problemDetails, "Failed to load your guess");
    }
  }

  protected async onSaveClicked() {
    this.isSavingGuess.set(true);
    try {
      const concertId = this.concertDetails()?.id;
      if (!concertId) {
        this.messageService.add({ severity: 'error', summary: 'Cannot save your guess', detail: 'Concert ID is missing' });
        return;
      }

      const guessItems = this.predictedSetlist().map(row => SubmitGuessPageComponent.getGuessItemFromRow(row));

      console.debug('Saving user guess for concert', concertId, 'with items:', guessItems);

      await this.gameService.saveUsersGuess(concertId, guessItems);
      this.messageService.add({ severity: 'success', summary: 'Your guess has been saved' });
    } catch (e) {
      const problemDetails = e as ProblemDetailsDto;
      this.problemDetailsToastService.showError(problemDetails, "Failed to save your guess");
    } finally {
      this.isSavingGuess.set(false);
    }
  }

  private static getGuessItemFromRow(row: PredictedSetlistRow): SetlistGuessItem {
    let type: GuessType;
    switch (row.item?.type) {
      case 'song':
        type = GuessType.song;
        break;
        // TODO: Variant?
      case 'mashup':
        type = GuessType.mashup;
        break;
      default:
        type = GuessType.empty;
    }

    return {
      id: row.item?.id,
      type: type
    } as SetlistGuessItem;
  }

  private static getRowFromGuessItem(item: SetlistGuessItem, index: number): PredictedSetlistRow {
    let predictedItem: PredictedItem | null = null;
    switch (item.type) {
      case GuessType.song:
        predictedItem = { type: 'song', id: item.id! };
        break;
      case GuessType.mashup:
        predictedItem = { type: 'mashup', id: item.id! };
        break;
      case GuessType.empty:
        predictedItem = null;
        break;
      default:
        throw new Error(`Unknown guess type: ${item.type}`);
    }

    return {
      rowId: index,
      item: predictedItem,
      variantId: null // TODO: Handle variants
    };
  }

  /** Value of the song select for a row */
  protected selectedKey(row: PredictedSetlistRow): string | null {
    return row.item ? toOptionKey(row.item) : null;
  }

  /** Variants which can be chosen for a row */
  protected variantsOfRow(row: PredictedSetlistRow): SongVariantDto[] {
    return row.item?.type === 'song' ? this.variantsBySongId().get(row.item.id) ?? [] : [];
  }

  /** Opens the full screen song picker for a row */
  protected openSongPicker(index: number): void {
    this.pickerIndex = index;
    this.songPicker().open(`Song ${index + 1}`, this.selectedKey(this.predictedSetlist()[index]));
  }

  /** Stores the choice made in the song picker, which stays open if the next row is still empty */
  protected onSongPicked(key: string | null): void {
    const index = this.pickerIndex;
    this.onSongChanged(index, key);

    if (key !== null && this.predictedSetlist()[index + 1].item === null) {
      this.openSongPicker(index + 1);
    } else {
      this.songPicker().close();
    }
  }

  /**
   * Stores the song or mashup of a row. After picking one, the select of the following row
   * is opened if that row is still empty, so users can enter songs in one go.
   */
  protected onSongChanged(index: number, key: string | null): void {
    const option = key === null ? undefined : this.optionsByKey().get(key);
    const item: PredictedItem | null = option ? { type: option.type, id: option.id } : null;
    this.updateRow(index, { item, variantId: null });

    if (item === null) return;

    if (item.type === 'song') {
      void this.loadVariants(item.id);
    }

    if (index === this.predictedSetlist().length - 1) {
      this.addRow();
    }

    if (!this.isSmallTouchscreen() && this.predictedSetlist()[index + 1].item === null) {
      // The next row might have just been added, so wait until it is rendered
      afterNextRender(() => this.songSelects()[index + 1]?.show(true), { injector: this.injector });
    }
  }

  /** Stores the variant of a row */
  protected onVariantChanged(index: number, variantId: number | null): void {
    this.updateRow(index, { variantId });
  }

  /**
   * Highlights the first match while filtering, so that Enter selects it
   */
  protected onSongFiltered(select: Select): void {
    // Skips the group headers, which are part of the options
    select.focusedOptionIndex.set(select.findFirstOptionIndex());
  }

  private updateRow(index: number, changes: Partial<PredictedSetlistRow>): void {
    this.predictedSetlist.update(rows =>
      rows.map((row, i) => i === index ? { ...row, ...changes } : row));
  }

  /** Loads the variants of a song once. Failed requests are retried on the next selection. */
  private async loadVariants(songId: number): Promise<void> {
    if (this.requestedVariants.has(songId)) return;
    this.requestedVariants.add(songId);

    try {
      const variants = await firstValueFrom(this.songsService.getVariantsOfSong(songId));
      this.variantsBySongId.update(map => new Map(map).set(songId, variants));
      // The variant select can move the rows below, so an open dropdown has to follow
      afterNextRender(
        () => this.songSelects().forEach(select => select.overlayViewChild()?.alignOverlay()),
        { injector: this.injector });
    } catch (e) {
      this.requestedVariants.delete(songId);
      console.error('Failed to load song variants:', e);
      this.problemDetailsToastService.showError(e as ProblemDetailsDto, "Failed to load song variants");
    }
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
    return { rowId: this.nextRowId++, item: null, variantId: null };
  }

  protected readonly DateTime = DateTime;
}
