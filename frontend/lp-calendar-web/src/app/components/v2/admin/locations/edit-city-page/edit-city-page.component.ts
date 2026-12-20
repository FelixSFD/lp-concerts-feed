import { Component, inject, viewChild } from '@angular/core';
import { ProblemDetailsToastService } from '../../../../../services/problem-details-toast.service';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { ConfirmationService, MessageService } from 'primeng/api';
import { LocationsService } from '../../../../../services/locations.service';
import {
  CountryDto, ProblemDetailsDto,
  UpdateCityRequestDto,
} from '../../../../../modules/lpshows-api/v3';
import { CityFormComponent, CityFormContent } from '../city-form/city-form.component';
import { Button } from 'primeng/button';
import { Card } from 'primeng/card';
import { ConfirmDialog } from 'primeng/confirmdialog';
import { TableModule } from 'primeng/table';

@Component({
  selector: 'app-edit-city-page',
  imports: [
    Button,
    Card,
    ConfirmDialog,
    TableModule,
    RouterLink,
    CityFormComponent
  ],
  templateUrl: './edit-city-page.component.html',
  styleUrl: './edit-city-page.component.css',
})
export class EditCityPageComponent {
  private activeRoute = inject(ActivatedRoute);
  private messageService = inject(MessageService);
  private readonly problemDetailsToastService = inject(ProblemDetailsToastService);
  private locationsService = inject(LocationsService);

  private cityFormComponent = viewChild(CityFormComponent);

  currentCityId: number = 0;
  currentCountryCode: string = "";

  isSaving$ = false;

  availableCountries$: CountryDto[] = [];

  ngOnInit() {
    this.locationsService.getCountries().subscribe({
      next: countries => {
        this.availableCountries$ = countries;
      },
      error: err => {
        console.error("Failed to load countries", err);
      }
    });

    this.activeRoute.data.subscribe(data => {
      console.debug("Resolved city data:", data);
      console.debug("Resolved type:", data['city'].type);

      if (data['city'].type === 'ErrorResponseDto') {
        this.messageService.add({severity: "error", summary: "Failed to load city", detail: data['city'].message, sticky: true});
        return;
      }

      this.currentCityId = data['city'].id;
      this.currentCountryCode = data['city'].countryCode;
      this.cityFormComponent()?.fillFormWith(data['city']);
    });
  }


  onSaveClicked(formContent: CityFormContent) {
    this.isSaving$ = true;

    let request: UpdateCityRequestDto = {
      stateCode: formContent.stateCode,
      name: formContent.name,
      nativeName: formContent.nativeName,
    };

    this.locationsService.updateCity(this.currentCountryCode, this.currentCityId, request).subscribe({
      next: updatedCity => {
        console.debug('Updated city', updatedCity);
        this.messageService.add({severity: "success", summary: "Successfully saved this city"});
        this.isSaving$ = false;
      },
      error: err => {
        let errorResponse: ProblemDetailsDto = err as ProblemDetailsDto;
        this.problemDetailsToastService.showError(errorResponse, "Failed to save city");
        this.isSaving$ = false;
      }
    });
  }
}
