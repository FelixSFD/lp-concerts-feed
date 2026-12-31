import { Component, computed, DestroyRef, ElementRef, inject, input, output, signal, viewChild } from '@angular/core';
import { FilterService } from 'primeng/api';
import { ButtonDirective } from 'primeng/button';
import { InputText } from 'primeng/inputtext';
import { SongOption, SongOptionGroup } from './song-option';

/**
 * Full screen song search for small touchscreens, where a dropdown has too little space next to the keyboard
 */
@Component({
  imports: [ButtonDirective, InputText],
  selector: 'app-song-picker-dialog',
  styleUrl: './song-picker-dialog.component.css',
  templateUrl: './song-picker-dialog.component.html',
})
export class SongPickerDialogComponent {
  private filterService = inject(FilterService);
  private dialog = viewChild.required<ElementRef<HTMLDialogElement>>('dialog');
  private searchInput = viewChild.required<ElementRef<HTMLInputElement>>('searchInput');
  private list = viewChild.required<ElementRef<HTMLElement>>('list');

  readonly groups = input.required<SongOptionGroup[]>();
  readonly loading = input(false);

  /** Key of the picked option, or `null` if the selection was removed */
  readonly picked = output<string | null>();

  protected heading = signal('');
  protected selectedKey = signal<string | null>(null);
  protected query = signal('');

  protected filteredGroups = computed(() => {
    const query = this.query().trim();
    const matches = (option: SongOption) => [option.title, option.acronym, option.searchText]
      .some(value => !!value && this.filterService.filters['contains'](value, query));

    return this.groups()
      .map(group => query ? { ...group, items: group.items.filter(matches) } : group)
      .filter(group => group.items.length > 0);
  });

  /** Keeps the dialog within the area which is not covered by the keyboard (iOS does not resize the page) */
  private readonly fitToViewport = () => {
    const viewport = window.visualViewport;
    if (!viewport) return;
    const style = this.dialog().nativeElement.style;
    style.top = `${viewport.offsetTop}px`;
    style.height = `${viewport.height}px`;
  };

  constructor() {
    window.visualViewport?.addEventListener('resize', this.fitToViewport);
    window.visualViewport?.addEventListener('scroll', this.fitToViewport);
    inject(DestroyRef).onDestroy(() => {
      window.visualViewport?.removeEventListener('resize', this.fitToViewport);
      window.visualViewport?.removeEventListener('scroll', this.fitToViewport);
    });
  }

  /**
   * Opens the dialog, or reuses it if it is already open.
   * Has to be called synchronously from a tap, otherwise iOS does not show the keyboard.
   */
  open(heading: string, selectedKey: string | null): void {
    this.heading.set(heading);
    this.selectedKey.set(selectedKey);
    this.query.set('');

    const dialog = this.dialog().nativeElement;
    if (!dialog.open) {
      dialog.showModal();
      this.fitToViewport();
    }

    const searchInput = this.searchInput().nativeElement;
    searchInput.value = '';
    searchInput.focus();
    this.list().nativeElement.scrollTop = 0;
  }

  close(): void {
    this.dialog().nativeElement.close();
  }

  protected onSearch(query: string): void {
    this.query.set(query);
    this.list().nativeElement.scrollTop = 0;
  }

  /** Picks the first match when the search is submitted with the keyboard */
  protected onEnter(): void {
    const first = this.filteredGroups()[0]?.items[0];
    if (this.query().trim() && first) {
      this.picked.emit(first.key);
    }
  }
}
