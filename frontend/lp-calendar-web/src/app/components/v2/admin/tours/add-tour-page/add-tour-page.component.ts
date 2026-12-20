import { Component, inject } from '@angular/core';
import { ProblemDetailsToastService } from '../../../../../services/problem-details-toast.service';
import { Router, RouterLink } from '@angular/router';
import { MessageService } from 'primeng/api';
import { ToursService } from '../../../../../services/tours.service';
import { CreateTourRequestDto, ProblemDetailsDto } from '../../../../../modules/lpshows-api/v3';
import { TourFormComponent, TourFormContent } from '../tour-form/tour-form.component';
import { Button } from 'primeng/button';
import { Card } from 'primeng/card';

@Component({
  selector: 'app-add-tour-page',
  imports: [
    Button,
    Card,
    RouterLink,
    TourFormComponent
  ],
  templateUrl: './add-tour-page.component.html',
  styleUrl: './add-tour-page.component.css',
})
export class AddTourPageComponent {
  private router = inject(Router);
  private messageService = inject(MessageService);
  private readonly problemDetailsToastService = inject(ProblemDetailsToastService);
  private toursService = inject(ToursService);

  isSaving$ = false;

  onSaveClicked(formContent: TourFormContent) {
    this.isSaving$ = true;

    const request: CreateTourRequestDto = {
      id: formContent.id,
      name: formContent.name,
    };

    this.toursService.createTour(request).subscribe({
      next: (createdTour) => {
        this.messageService.add({
          severity: 'success',
          summary: 'Successfully created tour',
        });
        this.router.navigate(['/', 'admin', 'tours', createdTour.id ?? formContent.id]).then();
      },
      error: (err) => {
        const errorResponse: ProblemDetailsDto = err as ProblemDetailsDto;
        this.problemDetailsToastService.showError(errorResponse, 'Failed to create tour', err?.message);
        this.isSaving$ = false;
      },
    });
  }
}
