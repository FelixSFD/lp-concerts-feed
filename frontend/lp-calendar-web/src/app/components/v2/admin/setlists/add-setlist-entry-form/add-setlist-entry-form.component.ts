import { Component, effect, inject, Input, OnInit, signal, viewChild } from '@angular/core';
import { HttpErrorResponse } from '@angular/common/http';
import {FormBuilder, FormControl, ReactiveFormsModule, Validators} from "@angular/forms";
import {SongsService} from '../../../../../services/songs.service';
import {
  AddSongExtraToSetlistEntryRequestDto,
  ProblemDetailsDto,
  RawSetlistEntryDto,
  SetlistActDto, SetlistEntrySongExtraDto,
  SongDto, SongMashupDto,
  SongVariantDto
} from '../../../../../modules/lpshows-api/v3';
import {NgTemplateOutlet} from '@angular/common';
import {SetlistsService} from '../../../../../services/setlists.service';
import {nullIfEmpty} from '../../../../../helper/string-helper'
import {
  SetlistEntrySongExtraFormComponent
} from '../setlist-entry-song-extra-form/setlist-entry-song-extra-form.component';
import {InputNumber} from 'primeng/inputnumber';
import {FloatLabel} from 'primeng/floatlabel';
import {Select} from 'primeng/select';
import {Button, ButtonSeverity} from 'primeng/button';
import {Dialog} from 'primeng/dialog';
import {InputText} from 'primeng/inputtext';
import {SelectButton} from 'primeng/selectbutton';
import {ToggleSwitch} from 'primeng/toggleswitch';
import {TableModule} from 'primeng/table';
import {ButtonGroup} from 'primeng/buttongroup';
import {Tooltip} from 'primeng/tooltip';
import {ConfirmationService, MessageService} from 'primeng/api';
import {ConfirmPopup} from 'primeng/confirmpopup';

@Component({
  selector: 'app-add-setlist-entry-form',
  imports: [
    ReactiveFormsModule,
    SetlistEntrySongExtraFormComponent,
    InputNumber,
    FloatLabel,
    Select,
    NgTemplateOutlet,
    Button,
    Dialog,
    InputText,
    SelectButton,
    ToggleSwitch,
    TableModule,
    ButtonGroup,
    Tooltip,
    ConfirmPopup
  ],
  templateUrl: './add-setlist-entry-form.component.html',
  styleUrl: './add-setlist-entry-form.component.css',
})
export class AddSetlistEntryFormComponent implements OnInit {
  private confirmationService = inject(ConfirmationService);
  private messageService = inject(MessageService);
  private formBuilder = inject(FormBuilder);
  private songService = inject(SongsService);
  private setlistsService = inject(SetlistsService);

  private static songVariantNormalVersion: SongVariantDto = {
    variantName: "Normal version"
  };

  protected confirmDeleteSongExtraKey = "confirm-delete-song-extra";

  @Input("setlist-id")
  setlistId = signal<number | undefined>(undefined);

  setlistEntryForm = this.formBuilder.group({
    entryType: new FormControl(AddSetlistEntryFormContent.entryTypeSong, [Validators.required]),
    sortNumber: new FormControl(0, [Validators.min(1), Validators.max(10000), Validators.required]),
    songNumber: new FormControl(0, [Validators.max(99)]),
    titleOverride: new FormControl('', [Validators.maxLength(63)]),
    extraNotes: new FormControl('', [Validators.maxLength(255)]),
    actNumber: new FormControl<number>(1, []),
    actTitle: new FormControl('', [Validators.maxLength(31)]),
    selectedAct: new FormControl<SetlistActDto | null>(null, []),
    selectedSong: new FormControl<SongDto | null>(null, []),
    selectedSongVariant: new FormControl<SongVariantDto>(AddSetlistEntryFormComponent.songVariantNormalVersion, []),
    selectedSongMashup: new FormControl<SongMashupDto | null>(null, []),
    wasPlayedFromRecording: new FormControl(false, []),
    wasRotationSong: new FormControl(false, []),
    wasWorldPremiere: new FormControl(false, []),
    wasLivePremiere: new FormControl(false, []),
  });

  addActForm = this.formBuilder.group({
    actNumber: new FormControl<number>(1, [Validators.required]),
    actTitle: new FormControl('', [Validators.required, Validators.minLength(3), Validators.maxLength(31)]),
  });

  addSongForm = this.formBuilder.group({
    songTitle: new FormControl('', [Validators.required, Validators.minLength(3), Validators.maxLength(31)]),
    songIsrc: new FormControl('', []),
  });

  selectedEntryType$ = signal<string>(AddSetlistEntryFormContent.entryTypeSong);

  availableSongMashups$ = signal<SongMashupDto[]>([]);
  availableSongs$ = signal<SongDto[]>([]);
  availableActs$ = signal<SetlistActDto[]>([]);

  variantsOfSelectedSong$ = signal<SongVariantDto[]>([AddSetlistEntryFormComponent.songVariantNormalVersion]);

  currentSongExtras$ = signal<SetlistEntrySongExtraDto[]>([]);

  showAddActDialog = signal(false);
  showAddSongDialog = signal(false);
  showAddSongFields = signal(false);
  showAddSongExtrasDialog = signal(false);

  isAddingSongExtra$ = signal(false);
  isDeletingSongExtra$ = signal(false);

  private addSongExtraFormComponent = viewChild(SetlistEntrySongExtraFormComponent);

  // To work around race conditions (entry loading before the select-fields), the entry can be stored here
  private storedEntry: RawSetlistEntryDto | null = null;
  private actsRequestVersion = 0;
  private pendingEntryActNumber: number | null = null;
  private locallyAddedActs = new Set<SetlistActDto>();
  private actsSetlistId: number | undefined;

  private loadActsEffect = effect(() => {
    let setlistId = this.setlistId();
    if (setlistId != null && setlistId > 0) {
      if (this.actsSetlistId !== setlistId) {
        if (this.actsSetlistId != null) {
          this.clearForm();
        }
        this.locallyAddedActs.clear();
        this.pendingEntryActNumber = null;
        this.availableActs$.set([]);
        this.actsSetlistId = setlistId;
      }
      this.loadActs(setlistId, false).then();
    } else {
      console.warn("No setlist ID provided in AddSetlistEntryFormComponent");
    }
  });

  ngOnInit(): void {
    this.setlistEntryForm.controls.selectedSongVariant.disable();

    this.setlistEntryForm.controls.entryType.valueChanges.subscribe(value => {
      this.selectedEntryType$.set(value ?? AddSetlistEntryFormContent.entryTypeSong);
    });

    this.setlistEntryForm.controls.selectedSong.valueChanges.subscribe(value => {
      this.onSongSelectionChanged(value);
    });

    this.songService
      .getAllSongs(true)
      .subscribe({
        next: data => {
          this.availableSongs$.set(data);
          console.debug("Loaded songs: ", this.availableSongs$());

          if (this.storedEntry) {
            console.debug("Has a stored entry: ", this.storedEntry);
            let songId = this.storedEntry.songId ?? 0;
            if (songId > 0) {
              this.setlistEntryForm.controls.selectedSong.setValue(this.availableSongs$().find(s => s.id == songId) ?? null);
              this.loadVariantsOfSelectedSong(songId);
            }
          }
        },
        error: err => {
          let errorResponse: ProblemDetailsDto = err as ProblemDetailsDto;
          this.messageService.add({
            severity: "danger",
            summary: "Could not load songs",
            detail: errorResponse?.detail ?? errorResponse?.['message'],
          });
        }
      });

    this.songService
      .getAllMashups(true)
      .subscribe({
        next: data => {
          this.availableSongMashups$.set(data);
          console.debug("Loaded mashups: ", this.availableSongMashups$());

          if (this.storedEntry) {
            console.debug("Has a stored entry: ", this.storedEntry);
            this.setlistEntryForm.controls.selectedSongMashup.setValue(this.availableSongMashups$().find(m => m.id == (this.storedEntry?.songMashupId ?? 0)) ?? null);
          }
        },
        error: err => {
          let errorResponse: ProblemDetailsDto = err as ProblemDetailsDto;
          this.messageService.add({
            severity: "error",
            summary: "Could not load mashups",
            detail: errorResponse?.detail ?? errorResponse?.['message'],
          });
        }
      });
  }

  private async loadActs(setlistId: number, cached: boolean = true) {
    const requestVersion = ++this.actsRequestVersion;
    try {
      const data = await this.setlistsService.getActsInSetlist(setlistId, cached);
      if (requestVersion !== this.actsRequestVersion || this.setlistId() !== setlistId) {
        return;
      }
      const selectedAct = this.setlistEntryForm.controls.selectedAct.value;
      for (const localAct of this.locallyAddedActs) {
        const savedAct = data.find(act => act.actNumber === localAct.actNumber);
        if (savedAct && savedAct.title === localAct.title) {
          this.locallyAddedActs.delete(localAct);
        } else {
          if (savedAct) {
            data.splice(data.indexOf(savedAct), 1);
          }
          data.push(localAct);
        }
      }
      const selectedNumber = selectedAct?.actNumber ?? this.pendingEntryActNumber;
      const refreshedSelection = selectedNumber == null ? undefined : data.find(act => act.actNumber === selectedNumber);
      if (selectedAct && !refreshedSelection) {
        data.push(selectedAct);
      }
      data.sort((a, b) => (a.actNumber ?? 0) - (b.actNumber ?? 0));
      this.availableActs$.set(data);
      console.debug("Loaded acts: ", this.availableActs$());

      if (refreshedSelection) {
        this.setlistEntryForm.controls.selectedAct.setValue(refreshedSelection);
        this.pendingEntryActNumber = null;
      }
    } catch (err: unknown) {
      if (requestVersion !== this.actsRequestVersion || this.setlistId() !== setlistId) {
        return;
      }
      const errorResponse = err instanceof HttpErrorResponse ? err as unknown as ProblemDetailsDto : undefined;
      this.messageService.add({
        severity: "error",
        summary: "Could not load acts",
        detail: errorResponse?.detail,
      });
    }
  }

  /** Refreshes act options without discarding the current form selection. */
  public async refreshActs(): Promise<void> {
    const setlistId = this.setlistId();
    if (setlistId != null && setlistId > 0) {
      await this.loadActs(setlistId, false);
    }
  }

  /** Stops restoring an entry's act after the user changes the selection. */
  public onActSelectionChanged(): void {
    this.pendingEntryActNumber = null;
  }

  public clearForm() {
    this.setlistEntryForm.reset();
    this.pendingEntryActNumber = null;
    this.isDeletingSongExtra$.set(false);
    this.isAddingSongExtra$.set(false);
    this.storedEntry = null;
  }


  onAddSongExtraClicked() {
    this.showAddSongExtrasDialog.set(true);
  }

  dismissAddExtraModal() {
    this.showAddSongExtrasDialog.set(false);
  }

  async onAddSongExtraConfirmed() {
    if (this.setlistId == null || this.storedEntry?.id == null) {
      this.messageService.add({
        severity: "danger",
        summary: "Setlist entry could not be identified!",
      });
      return;
    }

    this.isAddingSongExtra$.set(true);

    let formContent = this.addSongExtraFormComponent()?.readValuesFromForm();
    console.debug("Read extra from form: ", formContent);

    let addExtraRequest: AddSongExtraToSetlistEntryRequestDto = {
      type: formContent?.type,
      songId: Number(formContent?.songId ?? 0),
      description: formContent?.description,
    };

    try {
      const data = await this.setlistsService.addSongExtraToSetlistEntry(this.setlistId()!, this.storedEntry!.id!, addExtraRequest);
      console.debug("Response after adding extra: ", data);
      const songExtras = data.entry?.extras ?? [];
      if (this.storedEntry != null) {
        this.storedEntry.extras = songExtras;
      }

      this.currentSongExtras$.set(songExtras);

      this.dismissAddExtraModal();
    } catch (err: any) {
      let errorResponse: ProblemDetailsDto = err as ProblemDetailsDto;
      this.messageService.add({
        severity: "danger",
        summary: "Could not add extra to this entry",
        detail: errorResponse?.detail ?? errorResponse?.['message'],
      });
    } finally {
      this.isAddingSongExtra$.set(false);
    }
  }


  onDeleteSongExtraClicked(event: Event, extra: SetlistEntrySongExtraDto) {
    this.confirmationService.confirm({
      key: this.confirmDeleteSongExtraKey,
      target: event.currentTarget as EventTarget,
      message: "Do you really want to delete this extra?",
      icon: 'pi pi-info-circle',
      rejectButtonProps: {
        label: 'Cancel',
        severity: 'secondary',
        outlined: true
      },
      acceptButtonProps: {
        label: 'Delete',
        severity: 'danger'
      },
      accept: () => {
        this.confirmDeleteSongExtraConfirmationModal(extra);
      },
      reject: () => {
      }
    });
  }


  async confirmDeleteSongExtraConfirmationModal(extra: SetlistEntrySongExtraDto) {
    console.debug("Delete song extra", extra);

    let deleteId = extra?.id ?? null;
    if (deleteId == null) {
      console.warn("ID of extra not found", extra);
      return;
    }

    try {
      await this.setlistsService.deleteSongExtraFromSetlistEntry(this.setlistId() ?? 0, this.storedEntry?.id ?? "", deleteId);
      if (this.storedEntry != null) {
        this.storedEntry.extras = this.storedEntry.extras?.filter(e => e.id != deleteId);
      }

      this.currentSongExtras$.set(this.currentSongExtras$().filter(e => e.id != deleteId));
    } catch (err: any) {
      let errorResponse: ProblemDetailsDto = err as ProblemDetailsDto;
      this.messageService.add({
        severity: "danger",
        summary: "Could not delete song extra from this entry",
        detail: errorResponse?.detail ?? errorResponse?.['message'],
      });
    } finally {
      this.isDeletingSongExtra$.set(false);
      this.showAddSongExtrasDialog.set(false);
    }
  }


  onSongSelectionChanged(song: SongDto | null) {
    let songId = song?.id ?? 0;
    console.debug("Song selected: ", songId);

    if (songId > 0) {
      this.loadVariantsOfSelectedSong(songId);
      this.setlistEntryForm.controls.selectedSongVariant.enable();
    } else {
      this.setlistEntryForm.controls.selectedSongVariant.disable();
    }

    this.showAddSongFields.set(songId == -1);
  }

  onActAdd() {
    let newAct: SetlistActDto = {
      actNumber: Number(this.addActForm.value.actNumber),
      title: this.addActForm.value.actTitle,
    }

    console.debug("Add new Act", newAct);
    this.locallyAddedActs.add(newAct);
    const updatedActs = [...this.availableActs$(), newAct];
    updatedActs.sort((a, b) => (a.actNumber ?? 0) < (b.actNumber ?? 0) ? -1 : 1);
    this.availableActs$.set(updatedActs);
    this.setlistEntryForm.controls.selectedAct.setValue(newAct);
    this.showAddActDialog.set(false);
    this.addActForm.reset();
  }


  openAddActDialog() {
    const acts = this.availableActs$();
    this.addActForm.controls.actNumber.setValue((acts[acts.length - 1]?.actNumber ?? 0) + 1);
    this.showAddActDialog.set(true);
  }


  openAddSongDialog() {
    this.showAddSongDialog.set(true);
  }

  onSongAdd() {
    let newSong: SongDto = {
      title: this.addSongForm.value.songTitle,
      isrc: this.addSongForm.value.songIsrc,
    }

    console.debug("Add new song", newSong);
    const updatedSongs = [...this.availableSongs$(), newSong];
    updatedSongs.sort((a, b) => (a.title ?? "") < (b.title ?? "") ? -1 : 1);
    this.availableSongs$.set(updatedSongs);
    this.setlistEntryForm.controls.selectedSong.setValue(newSong);
    this.showAddSongDialog.set(false);
    this.addSongForm.reset();
  }


  public setSongNumber(songNumber: number) {
    this.setlistEntryForm.controls.songNumber.setValue(songNumber);
  }


  private loadVariantsOfSelectedSong(songId: number) {
    console.debug("Load Variants of selectedSong");
    this.setlistEntryForm.controls.selectedSongVariant.disable();
    this.variantsOfSelectedSong$.set([AddSetlistEntryFormComponent.songVariantNormalVersion]);

    this.songService.getVariantsOfSong(songId)
      .subscribe(variants => {
        console.debug("Loaded Variants of selectedSong", variants);
        this.variantsOfSelectedSong$.set([AddSetlistEntryFormComponent.songVariantNormalVersion, ...variants]);

        if (this.storedEntry) {
          let songVariantId = this.storedEntry.songVariantId ?? 0;
          let foundVariant = this.variantsOfSelectedSong$().find(e => e.id == songVariantId);
          this.setlistEntryForm.controls.selectedSongVariant.setValue(foundVariant ?? AddSetlistEntryFormComponent.songVariantNormalVersion);
        }

        this.setlistEntryForm.controls.selectedSongVariant.enable();
      });
  }


  public async loadEntry(setlistId: number, entryId: string) {
    this.setlistEntryForm.disable();

    try {
      const entry = await this.setlistsService.getSetlistEntry(setlistId, entryId);
      this.storedEntry = entry;

      console.debug("Loaded entry: ", this.storedEntry);

      console.debug("Available songs: ", this.availableSongs$());

      this.setlistEntryForm.controls.sortNumber.setValue(entry.sortNumber ?? null);
      this.setlistEntryForm.controls.songNumber.setValue(entry.songNumber ?? null);
      this.setlistEntryForm.controls.titleOverride.setValue(entry.title ?? null);
      this.setlistEntryForm.controls.extraNotes.setValue(entry.extraNotes ?? null);
      const entryAct = this.availableActs$().find(act => act.actNumber == entry.actNumber) ?? null;
      this.setlistEntryForm.controls.selectedAct.setValue(entryAct);
      this.pendingEntryActNumber = entryAct == null ? entry.actNumber ?? null : null;
      this.setlistEntryForm.controls.selectedSong.setValue(this.availableSongs$().find(s => s.id == (entry.songId ?? 0)) ?? null);
      if (entry.songId) {
        this.loadVariantsOfSelectedSong(entry.songId);
      }
      this.setlistEntryForm.controls.selectedSongMashup.setValue(this.availableSongMashups$().find(m => m.id == (entry.songMashupId ?? 0)) ?? null);
      this.setlistEntryForm.controls.wasWorldPremiere.setValue(entry.isWorldPremiere ?? false);
      this.setlistEntryForm.controls.wasPlayedFromRecording.setValue(entry.isPlayedFromRecording ?? false);
      this.setlistEntryForm.controls.wasRotationSong.setValue(entry.isRotationSong ?? false);
      this.setlistEntryForm.controls.wasLivePremiere.setValue(entry.isLivePremiere ?? false);

      if (entry.songVariantId != null && entry.songVariantId > 0) {
        this.setlistEntryForm.controls.entryType.setValue(AddSetlistEntryFormContent.entryTypeSong);
      } else if (entry.songId != null && entry.songId > 0) {
        this.setlistEntryForm.controls.entryType.setValue(AddSetlistEntryFormContent.entryTypeSong);
      } else if (entry.songMashupId != null && entry.songMashupId > 0) {
        this.setlistEntryForm.controls.entryType.setValue(AddSetlistEntryFormContent.entryTypeSongMashup);
      } else {
        console.debug("This is a free-text entry");
        this.setlistEntryForm.controls.entryType.setValue(AddSetlistEntryFormContent.entryTypeFreeText);
      }

      this.currentSongExtras$.set(this.storedEntry.extras ?? []);
    } catch (err: any) {
      let errorResponse: ProblemDetailsDto = err as ProblemDetailsDto;
      this.messageService.add({
        severity: "danger",
        summary: "Could not load entry",
        detail: errorResponse?.detail ?? errorResponse?.['message'],
      });
    } finally {
      this.setlistEntryForm.enable();
    }
  }


  public readValuesFromForm(): AddSetlistEntryFormContent {
    let entryType = this.selectedEntryType$();

    let sortNumber = this.setlistEntryForm.value.sortNumber?.valueOf();
    let songNumber = this.setlistEntryForm.value.songNumber?.valueOf();
    let titleOverride = this.setlistEntryForm.value.titleOverride?.valueOf() ?? null;
    let extraNotes = this.setlistEntryForm.value.extraNotes?.valueOf();
    let wasRotationSong = this.setlistEntryForm.value.wasRotationSong?.valueOf() ?? false;
    let wasPlayedFromRecording = this.setlistEntryForm.value.wasPlayedFromRecording?.valueOf() ?? false;
    let wasWorldPremiere = this.setlistEntryForm.value.wasWorldPremiere?.valueOf() ?? false;
    let wasLivePremiere = this.setlistEntryForm.value.wasLivePremiere?.valueOf() ?? false;

    let content: AddSetlistEntryFormContent = {
      entryType: entryType,
      sortNumber: sortNumber,
      songNumber: songNumber,
      titleOverride: nullIfEmpty(titleOverride),
      extraNotes: nullIfEmpty(extraNotes),
      wasRotationSong: wasRotationSong,
      wasPlayedFromRecording: wasPlayedFromRecording,
      wasWorldPremiere: wasWorldPremiere,
      wasLivePremiere: wasLivePremiere,
      selectedActNumber: this.setlistEntryForm.value.selectedAct?.actNumber,
      // these fields are not present in every case
      actNumber: this.setlistEntryForm.value.selectedAct?.actNumber,
      actTitle: this.setlistEntryForm.value.selectedAct?.title,
      selectedSongId: undefined,
      selectedSongVariantId: undefined,
      songIsrc: undefined,
      songTitle: undefined,
      songVariantDescription: undefined,
      songVariantName: undefined,
      selectedSongMashupId: undefined,
    }

    if (entryType == AddSetlistEntryFormContent.entryTypeSong) {
      console.debug("Adding fields about a song...");

      let song = this.setlistEntryForm.value.selectedSong;
      content.selectedSongId = song?.id;
      content.songTitle = nullIfEmpty(song?.title ?? null);
      content.songIsrc = nullIfEmpty(song?.isrc ?? null);

      let songVariantId = this.setlistEntryForm.value.selectedSongVariant?.id ?? 0;
      if (songVariantId != 0) {
        console.debug("The entry is a song variant!");
        content.entryType = AddSetlistEntryFormContent.entryTypeSongVariant;

        content.selectedSongVariantId = songVariantId;
        content.songVariantName = nullIfEmpty(this.setlistEntryForm.value.selectedSongVariant?.variantName);
        content.songVariantDescription = nullIfEmpty(this.setlistEntryForm.value.selectedSongVariant?.description);
      }
    } else if (entryType == AddSetlistEntryFormContent.entryTypeSongMashup) {
      console.debug("This entry is a song mashup...");
      content.selectedSongMashupId = this.setlistEntryForm.value.selectedSongMashup?.id;
    }

    return content;
  }


  public AddSetlistEntryFormContent = AddSetlistEntryFormContent;
  protected readonly SetlistEntryTypeSelectorItem = SetlistEntryTypeSelectorItem;
}


export class AddSetlistEntryFormContent {
  static entryTypeFreeText = "freeText";
  static entryTypeSong = "song";
  static entryTypeSongVariant = "songVariant";
  static entryTypeSongMashup = "songMashup";

  /**
   * Type of the entry.
   */
  entryType: string | undefined;

  /**
   * Number that is only used for sorting
   */
  sortNumber: number | undefined;

  /**
   * Number of the song in the setlist.
   */
  songNumber: number | undefined;

  /**
   * optional title that would override the title of the song or mashup in this entry
   */
  titleOverride: string | undefined | null;

  /**
   * Additional notes about this entry
   */
  extraNotes: string | undefined | null;

  /**
   * ID of the act that was selected. null if this entry does not contain a song. "-1" if a new act will be added
   */
  selectedActNumber: number | undefined | null;

  /**
   * Number of the act within the setlist. null if this entry is not part of an Act
   */
  actNumber: number | undefined;

  /**
   * Optional title of the act within the setlist. null if this entry is not part of an Act
   */
  actTitle: string | undefined | null;

  /**
   * ID of the song that was selected. null if this entry does not contain a song. "-1" if a new song will be added
   */
  selectedSongId: number | undefined | null;

  /**
   * If the selectedSongId is "-1", this field contains the title of the new song
   */
  songTitle: string | undefined | null;

  /**
   * If the selectedSongId is "-1", this field contains the ISRC of the new song
   */
  songIsrc: string | undefined | null;

  /**
   * ID of the song variant that was selected. null if this entry does not contain a song. "-1" if a new song will be added
   */
  selectedSongVariantId: number | undefined | null;

  /**
   * If the selectedSongVariantId is "-1", this field contains the name of the new variant
   */
  songVariantName: string | undefined | null;

  /**
   * If the selectedSongVariantId is "-1", this field contains the description of the new variant
   */
  songVariantDescription: string | undefined | null;

  /**
   * ID of the song mashup that was selected. null if this entry does not contain a song.
   */
  selectedSongMashupId: number | undefined | null;

  /**
   * true if the song was played from a recording
   */
  wasPlayedFromRecording: boolean = false;

  /**
   * true if this song changes between different sets on the same tour
   */
  wasRotationSong: boolean = false;

  /**
   * true if this was the world premiere of a new song
   */
  wasWorldPremiere: boolean = false;

  /**
   * true if this was the live premiere of a new song
   */
  wasLivePremiere: boolean = false;
}

/**
 * A type of entry the user can select
 */
export class SetlistEntryTypeSelectorItem {
  static possibleTypes: SetlistEntryTypeSelectorItem[] = [
    {
      value: AddSetlistEntryFormContent.entryTypeSong,
      label: "Song",
      severity: "primary",
    },
    {
      value: AddSetlistEntryFormContent.entryTypeSongMashup,
      label: "Mashup/Medley",
      severity: "info",
    },
    {
      value: AddSetlistEntryFormContent.entryTypeFreeText,
      label: "Custom",
      severity: "secondary",
    },
  ];

  value: string;
  label: string;
  severity: ButtonSeverity;

  constructor(label: string, value: string, severity: ButtonSeverity) {
    this.value = value;
    this.label = label;
    this.severity = severity;
  }
}
