import { Component, inject, OnInit } from '@angular/core';
import { ProblemDetailsToastService } from '../../../../../services/problem-details-toast.service';
import { MessageService } from 'primeng/api';
import { LocationsService } from '../../../../../services/locations.service';
import { Router, RouterLink } from '@angular/router';
import { CountryDto, CreateCityRequestDto, ProblemDetailsDto } from '../../../../../modules/lpshows-api/v3';
import { CityFormComponent, CityFormContent } from '../city-form/city-form.component';
import { Button } from 'primeng/button';
import { Card } from 'primeng/card';

@Component({
  selector: 'app-add-city-page',
  imports: [
    Button,
    Card,
    RouterLink,
    CityFormComponent
  ],
  templateUrl: './add-city-page.component.html',
  styleUrl: './add-city-page.component.css',
})
export class AddCityPageComponent implements OnInit {
  private messageService = inject(MessageService);
  private readonly problemDetailsToastService = inject(ProblemDetailsToastService);
  private locationsService = inject(LocationsService);
  private router = inject(Router);

  isAdding$ = false;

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
  }

  onSaveClicked(formContent: CityFormContent) {
    this.isAdding$ = true;

    let request: CreateCityRequestDto = {
      stateCode: formContent.stateCode ?? undefined,
      name: formContent.name,
      nativeName: formContent.nativeName,
    };

    this.locationsService.createCity(formContent.countryCode, request).subscribe({
      next: createdCity => {
        console.debug('Created new city', createdCity);
        this.isAdding$ = false;
        this.router.navigate(["/", "admin", "countries", createdCity.countryCode, "cities", createdCity.id]).catch(err => {
          this.messageService.add({severity: "error", summary: "Failed to navigate to the new city"});
        });
      },
      error: err => {
        let errorResponse: ProblemDetailsDto = err as ProblemDetailsDto;
        this.problemDetailsToastService.showError(errorResponse, "Could not create the city");
        this.isAdding$ = false;
      }
    });
  }
}
