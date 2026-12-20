import {Component, inject} from '@angular/core';
import { ProblemDetailsToastService } from '../../../../../services/problem-details-toast.service';
import {Router, RouterLink} from '@angular/router';
import {AlbumsService} from '../../../../../services/music/albums.service';
import {AlbumFormComponent, AlbumFormContent} from '../album-form/album-form.component';
import {MessageService} from 'primeng/api';
import {Button} from 'primeng/button';
import {Card} from 'primeng/card';
import { CreateAlbumRequestDto, ProblemDetailsDto } from '../../../../../modules/lpshows-api/v3';

@Component({
  selector: 'app-add-album-page',
  imports: [
    RouterLink,
    AlbumFormComponent,
    Button,
    Card
  ],
  templateUrl: './add-album-page.component.html',
  styleUrl: './add-album-page.component.css',
})
export class AddAlbumPageComponent {
  private albumsService = inject(AlbumsService);
  private messageService = inject(MessageService);
  private readonly problemDetailsToastService = inject(ProblemDetailsToastService);
  private router = inject(Router);

  isAdding$ = false;

  onSaveClicked(formContent: AlbumFormContent) {
    this.isAdding$ = true;

    let request: CreateAlbumRequestDto = {
      title: formContent.title,
      linkinpediaUrl: formContent.linkinpediaUrl,
    };

    this.albumsService.createAlbum(request).subscribe({
      next: createdAlbum => {
        console.debug('Created new album', createdAlbum);
        this.isAdding$ = false;
        this.router.navigate(["/", "admin", "albums", createdAlbum.id]).catch(err => {
          this.messageService.add({severity: "error", summary: "Failed to navigate to the new album"});
        });
      },
      error: err => {
        let errorResponse: ProblemDetailsDto = err as ProblemDetailsDto;
        this.problemDetailsToastService.showError(errorResponse, "Could not create the album");
        this.isAdding$ = false;
      }
    });
  }
}
