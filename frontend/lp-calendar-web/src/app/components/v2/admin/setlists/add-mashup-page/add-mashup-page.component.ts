import {Component, inject} from '@angular/core';
import { ProblemDetailsToastService } from '../../../../../services/problem-details-toast.service';
import {MashupFormComponent, MashupFormContent} from '../mashup-form/mashup-form.component';
import {SongsService} from '../../../../../services/songs.service';
import {Router, RouterLink} from '@angular/router';
import {Button} from 'primeng/button';
import {Card} from 'primeng/card';
import {MessageService} from 'primeng/api';
import { CreateSongMashupRequestDto, ProblemDetailsDto } from '../../../../../modules/lpshows-api/v3';

@Component({
  selector: 'app-add-mashup-page',
  imports: [
    MashupFormComponent,
    RouterLink,
    Button,
    Card
  ],
  templateUrl: './add-mashup-page.component.html',
  styleUrl: './add-mashup-page.component.css',
})
export class AddMashupPageComponent {
  private messageService = inject(MessageService);
  private readonly problemDetailsToastService = inject(ProblemDetailsToastService);
  private songsService = inject(SongsService);
  private router = inject(Router);

  isAdding$ = false;

  onSaveClicked(formContent: MashupFormContent) {
    this.isAdding$ = true;

    let request: CreateSongMashupRequestDto = {
      title: formContent.title,
      linkinpediaUrl: formContent.linkinpediaUrl,
      songIds: formContent.songs.map(s => s.id!)
    };

    this.songsService.createMashup(request).subscribe({
      next: createdMashup => {
        console.debug('Created new mashup', createdMashup);
        this.isAdding$ = false;
        this.router.navigate(["/", "admin", "mashups", createdMashup.id]).catch(err => {
          this.messageService.add({
            severity: 'error',
            summary: "Failed to navigate to the create mashup",
            detail: err.message,
          });
        });
      },
      error: err => {
        let errorResponse: ProblemDetailsDto = err as ProblemDetailsDto;
        this.problemDetailsToastService.showError(errorResponse, "Could not create mashup");
        this.isAdding$ = false;
      }
    });
  }
}
