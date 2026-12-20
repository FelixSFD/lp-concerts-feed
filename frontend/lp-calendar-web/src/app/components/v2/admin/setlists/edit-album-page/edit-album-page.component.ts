import {Component, inject, viewChild} from '@angular/core';
import { ProblemDetailsToastService } from '../../../../../services/problem-details-toast.service';
import {ActivatedRoute, RouterLink} from '@angular/router';
import {AlbumsService} from '../../../../../services/music/albums.service';
import {AlbumFormComponent, AlbumFormContent} from '../album-form/album-form.component';
import {MessageService} from 'primeng/api';
import {Button} from 'primeng/button';
import {Card} from 'primeng/card';
import { ProblemDetailsDto, UpdateAlbumRequestDto } from '../../../../../modules/lpshows-api/v3';

@Component({
  selector: 'app-edit-album-page',
  imports: [
    AlbumFormComponent,
    RouterLink,
    Button,
    Card
  ],
  templateUrl: './edit-album-page.component.html',
  styleUrl: './edit-album-page.component.css',
})
export class EditAlbumPageComponent {
  private activeRoute = inject(ActivatedRoute);
  private messageService = inject(MessageService);
  private readonly problemDetailsToastService = inject(ProblemDetailsToastService);
  private albumsService = inject(AlbumsService);

  private albumFormComponent = viewChild(AlbumFormComponent);

  currentAlbumId: number = 0;

  isSaving$ = false;


  ngOnInit() {
    this.activeRoute.data.subscribe(data => {
      console.debug("Resolved album data:", data);

      if (data['album'].type === 'ErrorResponseDto') {
        this.messageService.add({severity: "error", summary: "Failed to load album", detail: data['album'].message, sticky: true});
        return;
      }

      this.currentAlbumId = data['album'].id;
      this.albumFormComponent()?.fillFormWith(data['album']);
    });
  }


  onSaveClicked(formContent: AlbumFormContent) {
    this.isSaving$ = true;

    let request: UpdateAlbumRequestDto = {
      title: formContent.title,
      linkinpediaUrl: formContent.linkinpediaUrl,
    };

    this.albumsService.updateAlbum(this.currentAlbumId, request).subscribe({
      next: updatedAlbum => {
        console.debug('Updated album', updatedAlbum);
        this.messageService.add({severity: "success", summary: "Successfully saved this album"});
        this.isSaving$ = false;
      },
      error: err => {
        let errorResponse: ProblemDetailsDto = err as ProblemDetailsDto;
        this.problemDetailsToastService.showError(errorResponse, "Failed to save album");
        this.isSaving$ = false;
      }
    });
  }
}
