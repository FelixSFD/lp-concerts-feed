import {Component, inject, OnInit, viewChild} from '@angular/core';
import { ProblemDetailsToastService } from '../../../../../services/problem-details-toast.service';
import {ActivatedRoute, RouterLink} from '@angular/router';
import {SongsService} from '../../../../../services/songs.service';
import {MashupFormComponent, MashupFormContent} from '../mashup-form/mashup-form.component';
import {Button} from 'primeng/button';
import {Card} from 'primeng/card';
import {MessageService} from 'primeng/api';
import { ProblemDetailsDto, UpdateSongMashupRequestDto } from '../../../../../modules/lpshows-api/v3';

@Component({
  selector: 'app-edit-mashup-page',
  imports: [
    MashupFormComponent,
    RouterLink,
    Button,
    Card
  ],
  templateUrl: './edit-mashup-page.component.html',
  styleUrl: './edit-mashup-page.component.css',
})
export class EditMashupPageComponent implements OnInit {
  private activeRoute = inject(ActivatedRoute);
  private messageService = inject(MessageService);
  private readonly problemDetailsToastService = inject(ProblemDetailsToastService);
  private songsService = inject(SongsService);

  private mashupFormComponent = viewChild(MashupFormComponent);

  currentMashupId: number = 0;

  isSaving$ = false;


  ngOnInit() {
    this.activeRoute.params.subscribe(params => {
      let mashupId = params['mashupId'];
      if (mashupId != null && mashupId > 0) {
        this.currentMashupId = mashupId;
        this.loadMashup(mashupId);
      }
    });
  }


  onSaveClicked(formContent: MashupFormContent) {
    this.isSaving$ = true;

    let request: UpdateSongMashupRequestDto = {
      title: formContent.title,
      linkinpediaUrl: formContent.linkinpediaUrl,
      songIds: formContent.songs.map(s => s.id!)
    };

    this.songsService.updateMashup(this.currentMashupId, request).subscribe({
      next: createdMashup => {
        console.debug('Update mashup', createdMashup);
        this.messageService.add({
          severity: 'success',
          summary: 'Successfully saved mashup',
        });
        this.isSaving$ = false;
      },
      error: err => {
        let errorResponse: ProblemDetailsDto = err as ProblemDetailsDto;
        this.problemDetailsToastService.showError(errorResponse, 'Could not update mashup');
        this.isSaving$ = false;
      }
    });
  }


  private loadMashup(mashupId: number) {
    this.songsService.getMashup(mashupId, false)
      .subscribe({
        next: data => {
          this.mashupFormComponent()?.fillFormWith(data);
        },
        error: err => {
          let errorResponse: ProblemDetailsDto = err as ProblemDetailsDto;
          this.problemDetailsToastService.showError(errorResponse, 'Could not load mashup');
        }
      });
  }
}
