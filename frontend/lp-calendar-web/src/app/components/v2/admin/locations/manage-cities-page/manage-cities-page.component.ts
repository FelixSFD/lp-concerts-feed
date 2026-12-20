import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { ProblemDetailsToastService } from '../../../../../services/problem-details-toast.service';
import { ConfirmationService } from 'primeng/api';
import { LocationsService } from '../../../../../services/locations.service';
import { CityWithCountryDto, ProblemDetailsDto } from '../../../../../modules/lpshows-api/v3';import { Button } from 'primeng/button';
import { ButtonGroup } from 'primeng/buttongroup';
import { Card } from 'primeng/card';
import { ConfirmDialog } from 'primeng/confirmdialog';
import { FormsModule } from '@angular/forms';
import { IconField } from 'primeng/iconfield';
import { InputIcon } from 'primeng/inputicon';
import { InputText } from 'primeng/inputtext';
import { TableModule } from 'primeng/table';
import { RouterLink } from '@angular/router';
import { NgTemplateOutlet } from '@angular/common';

@Component({
  selector: 'app-manage-cities-page',
  imports: [
    Button,
    ButtonGroup,
    Card,
    ConfirmDialog,
    FormsModule,
    IconField,
    InputIcon,
    InputText,
    TableModule,
    RouterLink,
    NgTemplateOutlet
  ],
  templateUrl: './manage-cities-page.component.html',
  styleUrl: './manage-cities-page.component.css',
  changeDetection: ChangeDetectionStrategy.Eager,
})
export class ManageCitiesPageComponent {
  private readonly problemDetailsToastService = inject(ProblemDetailsToastService);
  private confirmationService = inject(ConfirmationService);
  private locationsService = inject(LocationsService);


  cities$ = signal<CityWithCountryDto[]>([]);

  isDeletingCity$ = signal(false);

  // true while data is being loaded
  isLoading$ = signal(false);

  globalSearchText$ = signal("");

  ngOnInit() {
    this.reloadList(false).then();
  }


  onDeleteCityClicked(event: Event, city: CityWithCountryDto) {
    this.confirmationService.confirm({
      target: event.target as EventTarget,
      message: `Do you want to delete the city "${city.name}"?`,
      header: 'Delete city',
      icon: 'pi pi-info-circle',
      rejectLabel: 'Cancel',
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
        this.onDeleteCityConfirm(city);
      }
    });
  }


  onDeleteCityConfirm(city: CityWithCountryDto) {
    this.isDeletingCity$.set(true);

    if (city) {
      this.locationsService.deleteCity(city.countryCode, Number(city.id))
        .subscribe({
          next: async () => {
            await this.reloadList(false);
            this.isDeletingCity$.set(false);
          },
          error: err => {
            let errorResponse: ProblemDetailsDto = err as ProblemDetailsDto;
            this.problemDetailsToastService.showError(errorResponse, "Could not delete city!");
            this.isDeletingCity$.set(false);
          }
        });
    }
  }


  private async reloadList(cached: boolean) {
    try {
      let cities = await this.locationsService.getCities(cached);
      this.cities$.set(cities);
    } catch (e) {
      let problemDetails: ProblemDetailsDto = e as ProblemDetailsDto;
      this.problemDetailsToastService.showError(problemDetails, "Failed to load the cities");
    }
  }
}
