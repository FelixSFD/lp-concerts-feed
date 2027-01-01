import { Component } from '@angular/core';
import {RouterOutlet} from "@angular/router";
import { AutoBreadcrumbsComponent } from '../../auto-breadcrumbs/auto-breadcrumbs.component';

@Component({
  imports: [
    RouterOutlet,
    AutoBreadcrumbsComponent
  ],
  selector: 'app-setlist-game-wrapper',
  styleUrl: './setlist-game-wrapper.component.css',
  templateUrl: './setlist-game-wrapper.component.html',
})
export class SetlistGameWrapperComponent {
}
