import { Component, inject, OnInit, signal } from '@angular/core';
import { ProblemDetailsToastService } from '../../../../../services/problem-details-toast.service';
import { MessageService } from 'primeng/api';
import { LocationsService } from '../../../../../services/locations.service';
import { Router, RouterLink } from '@angular/router';
import { CountryDto, CreateVenueRequestDto, ProblemDetailsDto } from '../../../../../modules/lpshows-api/v3';
import { VenueFormComponent, VenueFormContent } from '../venue-form/venue-form.component';
import { Button } from 'primeng/button';
import { Card } from 'primeng/card';

@Component({
  selector: 'app-add-venue-page',
  imports: [
    VenueFormComponent,
    Button,
    Card,
    RouterLink
  ],
  templateUrl: './add-venue-page.component.html',
  styleUrl: './add-venue-page.component.css',
})
export class AddVenuePageComponent implements OnInit {
  private messageService = inject(MessageService);
  private readonly problemDetailsToastService = inject(ProblemDetailsToastService);
  private locationsService = inject(LocationsService);
  private router = inject(Router);

  isAdding$ = false;

  availableCountries$ = signal<CountryDto[]>([]);

  ngOnInit() {
    this.locationsService.getCountries().subscribe({
      next: countries => {
        this.availableCountries$.set(countries);
      },
      error: err => {
        let errorResponse: ProblemDetailsDto = err as ProblemDetailsDto;
        this.problemDetailsToastService.showError(errorResponse, "Could not load countries!");
      }
    });
  }

  onSaveClicked(formContent: VenueFormContent) {
    this.isAdding$ = true;

    let request: CreateVenueRequestDto = {
      countryCode: formContent.countryCode,
      stateCode: formContent.stateCode ?? undefined,
      cityId: formContent.cityId,
      currentName: formContent.currentName,
      timeZoneId: formContent.timeZoneId,
      latitude: formContent.latitude ?? null,
      longitude: formContent.longitude ?? null,
    };

    this.locationsService.createVenue(request).subscribe({
      next: createdVenue => {
        console.debug('Created new venue', createdVenue);
        this.isAdding$ = false;
        this.router.navigate(["/", "admin", "venues", createdVenue.id]).catch(err => {
          this.messageService.add({severity: "error", summary: "Failed to navigate to the new venue"});
        });
      },
      error: err => {
        let errorResponse: ProblemDetailsDto = err as ProblemDetailsDto;
        this.problemDetailsToastService.showError(errorResponse, "Could not create the venue");
        this.isAdding$ = false;
      }
    });
  }
}
