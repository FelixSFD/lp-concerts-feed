import { Component, effect, inject, OnInit, signal, viewChild, viewChildren } from '@angular/core';
import { ProblemDetailsToastService } from '../../../../../services/problem-details-toast.service';
import { HttpErrorResponse } from '@angular/common/http';
import {FormBuilder, FormControl, FormsModule, ReactiveFormsModule, Validators} from '@angular/forms';
import {ActivatedRoute, RouterLink} from '@angular/router';
import {SetlistEntry} from '../../../../../data/setlists/setlist-entry';
import {
  AddSetlistEntryFormComponent
} from '../add-setlist-entry-form/add-setlist-entry-form.component';
import {SetlistEntryIconsComponent} from '../../../setlists/setlist-entry-icons/setlist-entry-icons.component';
import {ButtonDirective} from 'primeng/button';
import {Card} from 'primeng/card';
import {Divider} from 'primeng/divider';
import {TableModule, TableRowReorderEvent} from 'primeng/table';
import {ButtonGroup} from 'primeng/buttongroup';
import {ConfirmDialog} from 'primeng/confirmdialog';
import {ConfirmationService, MessageService} from 'primeng/api';
import {Dialog} from 'primeng/dialog';
import {FloatLabel} from 'primeng/floatlabel';
import {InputText} from 'primeng/inputtext';
import {InputGroup} from 'primeng/inputgroup';
import {InputGroupAddon} from 'primeng/inputgroupaddon';
import {Inplace} from 'primeng/inplace';
import {AutoFocus} from 'primeng/autofocus';
import { SetlistsService } from '../../../../../services/setlists.service';
import {
  ProblemDetailsDto,
  SetlistActDto,
  SetlistDto,
  UpdateSetlistHeaderRequestDto
} from '../../../../../modules/lpshows-api/v3';
import { SetlistGameService } from '../../../../../services/setlist-game.service';

@Component({
  selector: 'app-edit-setlist-page',
  imports: [
    FormsModule,
    ReactiveFormsModule,
    AddSetlistEntryFormComponent,
    SetlistEntryIconsComponent,
    RouterLink,
    ButtonDirective,
    Card,
    Divider,
    TableModule,
    ButtonGroup,
    ConfirmDialog,
    Dialog,
    FloatLabel,
    InputText,
    InputGroup,
    InputGroupAddon,
    Inplace,
    AutoFocus
  ],
  templateUrl: './edit-setlist-page.component.html',
  styleUrl: './edit-setlist-page.component.css',
})
export class EditSetlistPageComponent implements OnInit {
  private formBuilder = inject(FormBuilder);
  private activeRoute = inject(ActivatedRoute);
  private setlistService = inject(SetlistsService);
  private setlistGameService = inject(SetlistGameService);
  private confirmationService = inject(ConfirmationService);
  private messageService = inject(MessageService);
  private readonly problemDetailsToastService = inject(ProblemDetailsToastService);

  private addEntryFormComponent = viewChild(AddSetlistEntryFormComponent);
  private entryForms = viewChildren(AddSetlistEntryFormComponent);
  private actsRequestVersion = 0;
  private entriesRequestVersion = 0;

  currentSetlistId = signal<number>(0);

  setlistForm = this.formBuilder.group({
    concertId: new FormControl('', [Validators.required]),
    concertTitle: new FormControl('', [Validators.required]),
    setName: new FormControl('', []),
    linkinpediaUrl: new FormControl('', [Validators.pattern(/^https?:\/\/(www\.)?[-a-zA-Z0-9@:%._\+~#=]{1,256}\.[a-zA-Z0-9()]{1,6}\b([-a-zA-Z0-9()@:%_\+.~#?&\/=]*)/)]),
  });

  isSaving = signal(false);

  isAddingEntry = signal(false);
  isEditingEntry = signal(false);

  isPendingReorder = signal(false);

  isShowingAddEntryDialog = signal(false);
  isShowingEditEntryDialog = signal(false);

  // Setlist entry that will be edited. Is used to store the data for the form
  entryToEdit = signal<SetlistEntry | null>(null);

  // property to show whether the setlist is currently being deleted
  entryDeleting = signal(false);

  setlistEntries = signal<SetlistEntry[]>([]);
  setlistActs = signal<SetlistActDto[]>([]);
  isLoadingActs = signal(true);
  actsLoadFailed = signal(false);
  editingActNumber = signal<number | null>(null);
  actTitleDraft = signal('');
  isSavingAct = signal(false);
  editedActMissing = signal(false);

  // setlist game status signals
  protected isMainSetlist = signal<boolean | null>(null);

  private concertIdFieldEnabledEffect = effect(() => {
    if (this.isMainSetlist()) {
      this.setlistForm.controls.concertId.disable();
    } else {
      this.setlistForm.controls.concertId.enable();
    }
  });

  ngOnInit() {
    this.activeRoute.params.subscribe(params => {
      const setlistId = Number(params['setlistId']);
      if (Number.isInteger(setlistId) && setlistId > 0) {
        this.currentSetlistId.set(setlistId);
        this.editingActNumber.set(null);
        this.editedActMissing.set(false);
        this.setlistActs.set([]);
        this.setlistEntries.set([]);
        void this.loadSetlist(setlistId, true);
      }
    });
  }

  private async loadSetlist(setlistId: number, includeFormAndEntries: boolean) {
    const actsVersion = ++this.actsRequestVersion;
    const entriesVersion = includeFormAndEntries ? ++this.entriesRequestVersion : this.entriesRequestVersion;
    this.isLoadingActs.set(true);
    this.actsLoadFailed.set(false);
    this.isMainSetlist.set(null);

    try {
      const setlistResult = await this.setlistService.getCompleteSetlist(setlistId, false);
      if (this.currentSetlistId() !== setlistId) {
        return;
      }

      this.isMainSetlist.set(setlistResult.isMainSetlist ?? false);

      if (actsVersion === this.actsRequestVersion) {
        const acts = [...(setlistResult.acts ?? [])];
        const editingAct = this.setlistActs().find(act => act.actNumber === this.editingActNumber());
        const missing = !!editingAct && !acts.some(act => act.actNumber === editingAct.actNumber);
        this.editedActMissing.set(missing);
        if (editingAct && missing) {
          acts.push(editingAct);
        }
        this.setlistActs.set(acts.sort((a, b) => (a.actNumber ?? 0) - (b.actNumber ?? 0)));
      }
      if (includeFormAndEntries && entriesVersion === this.entriesRequestVersion) {
        this.fillFormFromDto(setlistResult);
        this.setlistEntries.set(setlistResult.entries?.map(SetlistEntry.fromDto) ?? []);
      }
    } catch (err: unknown) {
      if (this.currentSetlistId() !== setlistId ||
          (actsVersion !== this.actsRequestVersion && (!includeFormAndEntries || entriesVersion !== this.entriesRequestVersion))) {
        return;
      }
      const errorResponse = err instanceof HttpErrorResponse ? err as unknown as ProblemDetailsDto : undefined;
      if (actsVersion === this.actsRequestVersion) {
        this.actsLoadFailed.set(true);
      }
      this.problemDetailsToastService.showError(errorResponse, 'Could not refresh setlist');
    } finally {
      if (this.currentSetlistId() === setlistId && actsVersion === this.actsRequestVersion) {
        this.isLoadingActs.set(false);
      }
    }
  }

  private async reloadCurrentSetlist() {
    await Promise.all([
      this.loadSetlist(this.currentSetlistId(), true),
      ...this.entryForms().map(form => form.refreshActs()),
    ]);
  }

  /** Starts editing an act without changing its saved title. */
  startActEdit(act: SetlistActDto) {
    if (act.actNumber == null || this.editingActNumber() != null || this.isSavingAct()) {
      return;
    }
    this.actTitleDraft.set(act.title ?? '');
    this.editingActNumber.set(act.actNumber);
  }

  /** Discards the current act title draft. */
  cancelActEdit() {
    if (!this.isSavingAct()) {
      if (this.editedActMissing()) {
        this.setlistActs.update(acts => acts.filter(act => act.actNumber !== this.editingActNumber()));
      }
      this.editingActNumber.set(null);
      this.editedActMissing.set(false);
      this.actTitleDraft.set('');
    }
  }

  /** Saves the edited title and refreshes the setlist and act selectors. */
  async saveActEdit() {
    const actNumber = this.editingActNumber();
    const setlistId = this.currentSetlistId();
    const title = this.actTitleDraft();
    if (actNumber == null || this.isSavingAct() || title.length > 31) {
      return;
    }

    this.isSavingAct.set(true);
    try {
      await this.setlistService.updateSetlistAct(setlistId, actNumber, { title: title || null });
      if (this.currentSetlistId() !== setlistId) {
        return;
      }
      this.setlistActs.update(acts => acts.map(act => act.actNumber === actNumber ? { ...act, title: title || null } : act));
      this.editingActNumber.set(null);
      this.editedActMissing.set(false);
      this.actTitleDraft.set('');
      this.messageService.add({ severity: 'success', summary: 'Act updated successfully' });
      await Promise.all([
        this.loadSetlist(setlistId, false),
        ...this.entryForms().map(form => form.refreshActs()),
      ]);
    } catch (err: unknown) {
      if (this.currentSetlistId() !== setlistId) {
        return;
      }
      const errorResponse = err instanceof HttpErrorResponse ? err as unknown as ProblemDetailsDto : undefined;
      this.problemDetailsToastService.showError(errorResponse, 'Could not update act');
    } finally {
      this.isSavingAct.set(false);
    }
  }

  private fillFormFromDto(setlist: SetlistDto) {
    this.setlistForm.controls.concertId.setValue(setlist.concertId ?? null);
    this.setlistForm.controls.concertTitle.setValue(setlist.concertTitle ?? null);
    this.setlistForm.controls.linkinpediaUrl.setValue(setlist.linkinpediaUrl ?? null);
    this.setlistForm.controls.setName.setValue(setlist.setName ?? null);
  }

  private makeRequestDtoFromFormData(): UpdateSetlistHeaderRequestDto {
    let concertId = this.setlistForm.getRawValue().concertId?.valueOf();
    let linkinpediaUrl = this.setlistForm.value.linkinpediaUrl?.valueOf();
    let setName = this.setlistForm.value.setName?.valueOf();

    console.log('concertId', concertId);
    console.log('linkinpediaUrl', linkinpediaUrl);

    let request: UpdateSetlistHeaderRequestDto = {
      concertId: concertId!,
      setName: setName,
      linkinpediaUrl: linkinpediaUrl,
    };

    console.debug("Request: ", request);

    return request;
  }

  private getLargestSongNumber(): number {
    const entries = this.setlistEntries();
    return entries
      .sort((a, b) => b.songNumber - a.songNumber)
      .map(e => e.songNumber)
      .at(0) ?? 0;
  }

  async onSaveClicked() {
    this.isSaving.set(true);
    let request = this.makeRequestDtoFromFormData();

    try {
      await this.setlistService.updateSetlistHeader(this.currentSetlistId(), request)

      this.messageService.add({
        severity: 'success',
        summary: 'Successfully updated successfully',
      });
    } catch (err) {
      let errorResponse: ProblemDetailsDto = err as ProblemDetailsDto;
      this.problemDetailsToastService.showError(errorResponse, 'Could not update setlist');
    } finally {
      this.isSaving.set(false);
    }
  }

  openConcertDetailsClicked() {
    let concertId = this.setlistForm.getRawValue().concertId?.valueOf();
    if (concertId?.length == 0) {
      return;
    }

    window.open("/concerts/" + concertId, "_blank");
  }


  openLinkinpediaUrlClicked() {
    let url = this.setlistForm.value.linkinpediaUrl?.valueOf();
    if (url?.length == 0) {
      return;
    }

    window.open(url, "_blank");
  }


  onAddEntryClicked() {
    let largestSongNumber = this.getLargestSongNumber();
    console.debug("Largest Song Number right now: ", largestSongNumber);
    this.addEntryFormComponent()?.clearForm();
    this.addEntryFormComponent()?.setSongNumber(largestSongNumber + 1);

    this.isShowingAddEntryDialog.set(true);
  }


  async onAddEntryConfirm() {
    this.isAddingEntry.set(true);

    // read the values from the form
    console.debug("Found component: ", this.addEntryFormComponent);
    let formValues = this.addEntryFormComponent()?.readValuesFromForm();
    console.debug("Values read from form: ", formValues);

    if (formValues != null) {
      try {
        await this.setlistService.addSetlistEntry(formValues, this.currentSetlistId());
        console.debug("Added setlist entry");

        this.messageService.add({
          severity: 'success',
          summary: 'Entry was added successfully',
        });

        await this.reloadCurrentSetlist();

        this.dismissAddEntryModal();
      } catch (err) {
        let errorResponse: ProblemDetailsDto = err as ProblemDetailsDto;
        this.problemDetailsToastService.showError(errorResponse, 'Could not add entry to setlist');
        this.dismissAddEntryModal();
      } finally {
        this.isAddingEntry.set(false);
      }
    } else {
      this.messageService.add({
        severity: 'error',
        summary: 'Failed to read form data!',
      });
      this.isAddingEntry.set(false);
    }
  }


  onRowReordered(event: TableRowReorderEvent) {
    console.debug("RowReordered: ", event);
    this.isPendingReorder.set(true);
  }


  onRemoveMainSetlistClicked() {
    const concertId = this.setlistForm.controls.concertId.getRawValue();
    if (!concertId) {
      console.debug("Concert ID is not set, cannot remove main setlist");
      this.messageService.add({
        severity: 'error',
        summary: 'Failed to remove main setlist!',
        detail: 'Concert ID is not set.'
      });
      return;
    }

    this.confirmationService.confirm({
      message: 'Do you want to remove this setlist as the main setlist for the concert?',
      header: 'Remove main setlist',
      icon: 'pi pi-exclamation-triangle',
      acceptLabel: 'Remove main setlist',
      acceptButtonProps: {
        severity: 'danger'
      },
      rejectLabel: 'Cancel',
      rejectButtonProps: {
        severity: 'secondary',
        outlined: true
      },
      accept: async () => {
        try {
          this.isMainSetlist.set(null);
          await this.setlistGameService.UnsetMainSetlist(concertId);

          this.messageService.add({
            severity: 'success',
            summary: 'Successfully removed main setlist',
          });

          this.reloadMainSetlistStatus().then();
        } catch (err) {
          let errorResponse: ProblemDetailsDto = err as ProblemDetailsDto;
          this.problemDetailsToastService.showError(errorResponse, 'Could not remove main setlist');
        }
      }
    });
  }


  onSetMainSetlistClicked() {
    const concertId = this.setlistForm.controls.concertId.getRawValue();
    const setlistId = this.currentSetlistId();

    if (!concertId) {
      console.debug("Concert ID is not set, cannot set main setlist");
      this.messageService.add({
        severity: 'error',
        summary: 'Failed to set main setlist!',
        detail: 'Concert ID is not set.'
      });
      return;
    }

    this.confirmationService.confirm({
      message: 'Do you want to set this setlist as the main setlist for the concert?\n<br />This will have an effect on the setlist game results.',
      header: 'Set as main setlist',
      icon: 'pi pi-exclamation-triangle',
      acceptLabel: 'Set main setlist',
      acceptButtonProps: {
        severity: 'success'
      },
      acceptIcon: 'pi pi-check',
      rejectLabel: 'Cancel',
      rejectButtonProps: {
        severity: 'secondary',
        outlined: true
      },
      accept: async () => {
        try {
          this.isMainSetlist.set(null);
          await this.setlistGameService.SetMainSetlistForConcert(setlistId, concertId);

          this.messageService.add({
            severity: 'success',
            summary: 'Successfully set main setlist',
          });

          this.reloadMainSetlistStatus().then();
        } catch (err) {
          let errorResponse: ProblemDetailsDto = err as ProblemDetailsDto;
          this.problemDetailsToastService.showError(errorResponse, 'Could not set main setlist');
        }
      }
    });
  }


  onTriggerGameResultEvaluationClicked() {
    const concertId = this.setlistForm.controls.concertId.getRawValue();

    if (!concertId) {
      console.debug("Concert ID is not set, cannot trigger game result evaluation");
      this.messageService.add({
        severity: 'error',
        summary: 'Failed to trigger game result evaluation!',
        detail: 'Concert ID is not set.'
      });
      return;
    }

    this.confirmationService.confirm({
      message: 'Do you want to trigger the game result evaluation for this concert?\n<br />' +
        'Only do this if you are sure that this is the complete version of the setlist and we don\'t expect any major changes.',
      header: 'Trigger game result evaluation',
      icon: 'pi pi-exclamation-triangle',
      acceptLabel: 'Finish game',
      acceptButtonProps: {
        severity: 'warn'
      },
      acceptIcon: 'pi pi-check',
      rejectLabel: 'Cancel',
      rejectButtonProps: {
        severity: 'secondary',
        outlined: true
      },
      accept: async () => {
        try {
          this.isMainSetlist.set(null);
          await this.setlistGameService.TriggerGameResultEvaluationForConcert(concertId);

          this.messageService.add({
            severity: 'success',
            summary: 'Successfully triggered game result evaluation!',
          });
        } catch (err) {
          let errorResponse: ProblemDetailsDto = err as ProblemDetailsDto;
          this.problemDetailsToastService.showError(errorResponse, 'Could not trigger game result evaluation');
        }
      }
    });
  }


  private async reloadMainSetlistStatus() {
    const concertId = this.setlistForm.controls.concertId.getRawValue();
    if (!concertId) {
      console.debug("Concert ID is not set, cannot check main setlist status");
      this.isMainSetlist.set(null);
      return;
    }

    await this.setlistGameService.IsMainSetlistForConcert(this.currentSetlistId(), concertId)
      .then(isMain => {
        if (this.setlistForm.controls.concertId.getRawValue() === concertId) {
          this.isMainSetlist.set(isMain);
        }
      })
      .catch(err => {
        console.debug("Failed to check main setlist status:", err);
        this.isMainSetlist.set(null);
      });
  }


  async onSaveOrderClicked() {
    console.debug("Save new order...");
    this.isSaving.set(true);

    try {
      await this.setlistService.applyNewEntryOrder(this.currentSetlistId(), this.setlistEntries().map(e => e.id));

      this.messageService.add({
        severity: 'success',
        summary: 'Successfully reordered setlist entries',
      });
      this.isPendingReorder.set(false);
    } catch (err) {
      let errorResponse: ProblemDetailsDto = err as ProblemDetailsDto;
      this.problemDetailsToastService.showError(errorResponse, 'Could not reorder setlist');
      this.isSaving.set(false);
    } finally {
      this.isPendingReorder.set(false);
    }
  }


  dismissAddEntryModal() {
    this.isShowingAddEntryDialog.set(false);
  }


  onDeleteEntryClicked(event: Event, entry: SetlistEntry) {
    this.confirmationService.confirm({
      target: event.target as EventTarget,
      message: `Do you want to delete the entry "${entry.title}"?`,
      header: 'Delete setlist entry',
      icon: 'pi pi-info-circle',
      rejectLabel: 'Cancel',
      rejectButtonProps: {
        label: 'Cancel',
        severity: 'secondary',
        outlined: true
      },
      acceptButtonProps: {
        label: 'Delete',
        severity: 'error'
      },

      accept: async () => {
        await this.onDeleteEntryConfirm(entry);
      }
    });
  }


  async onDeleteEntryConfirm(entry: SetlistEntry) {
    let id = entry.id;
    console.debug("Will delete setlist entry: " + id);

    try {
      await this.setlistService.deleteSetlistEntry(this.currentSetlistId(), id);

      console.debug("DELETE setlist request entry finished");
      this.entryDeleting.set(false);
      await this.reloadCurrentSetlist();
    } catch (err) {
      let errorResponse: ProblemDetailsDto = err as ProblemDetailsDto;
      console.warn("Failed to delete setlist entry:", err);
      this.entryDeleting.set(false);

      this.problemDetailsToastService.showError(errorResponse, 'Could not delete setlist entry');
    }
  }


  onEditEntryClicked(content: AddSetlistEntryFormComponent, entry: SetlistEntry) {
    console.debug("Content: ", content);
    this.entryToEdit.set(entry);

    if (this.entryToEdit() == null) {
      return;
    }

    this.isShowingEditEntryDialog.set(true);
    content?.clearForm();
    content?.loadEntry(this.currentSetlistId(), entry.id);
  }


  async onEditEntryConfirm(content: AddSetlistEntryFormComponent) {
    let entry = this.entryToEdit();
    if (entry == null) {
      return;
    }

    this.isEditingEntry.set(true);

    let id = entry.id;
    console.debug("Will edit setlist entry: " + id);

    let formValues = content.readValuesFromForm();
    console.debug("Values read from form: ", formValues);

    if (formValues != null) {
      try {
        await this.setlistService.updateSetlistEntry(formValues, this.currentSetlistId(), id);

        this.messageService.add({
          severity: 'success',
          summary: 'Entry was updated successfully',
        });

        await this.reloadCurrentSetlist();
      } catch (err) {
        let errorResponse: ProblemDetailsDto = err as ProblemDetailsDto;
        this.problemDetailsToastService.showError(errorResponse, 'Could not update setlist entry');
      } finally {
        this.entryToEdit.set(null);
        this.isEditingEntry.set(false);
      }
    } else {
      this.messageService.add({
        severity: 'error',
        summary: 'Failed to read form data',
      });
      this.isEditingEntry.set(false);
    }
  }


  dismissEditEntryModal() {
    this.isShowingEditEntryDialog.set(false);
    this.entryToEdit.set(null);
  }
}
