import { Component, Input, signal } from '@angular/core';
import {defaultShowType} from '../../../app.config';
import {Tag} from 'primeng/tag';
import {Tooltip} from 'primeng/tooltip';
import {ConcertBadgesData} from '../concert-details/concert-details.view-model';
import { ConcertStatusValueDto } from "../../../modules/lpshows-api/v3";

@Component({
  selector: 'app-concert-badges',
  imports: [
    Tag,
    Tooltip
  ],
  templateUrl: './concert-badges.component.html',
  styleUrl: './concert-badges.component.css'
})
export class ConcertBadgesComponent {
  @Input("concert")
  concert$: ConcertBadgesData | null = null;

  protected readonly ConcertStatusValueDto = ConcertStatusValueDto;
  protected readonly defaultShowType = defaultShowType;
}
