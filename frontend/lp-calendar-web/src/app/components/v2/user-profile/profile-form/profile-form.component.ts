import {Component, computed, DestroyRef, effect, inject, input, output, signal, untracked} from '@angular/core';
import {takeUntilDestroyed, toSignal} from '@angular/core/rxjs-interop';
import {FormControl, FormGroup, ReactiveFormsModule, Validators} from '@angular/forms';
import {ButtonDirective} from 'primeng/button';
import {FloatLabel} from 'primeng/floatlabel';
import {Fluid} from 'primeng/fluid';
import {InputText} from 'primeng/inputtext';
import {Select} from 'primeng/select';
import {CountryDto, UpdateUserProfileDto} from '../../../../modules/lpshows-api/v3';
import {LocationsService} from '../../../../services/locations.service';
import {UsersService} from '../../../../services/users.service';

/**
 * Shared editor for the public fields of a user profile.
 */
@Component({
  selector: 'app-profile-form',
  imports: [ReactiveFormsModule, ButtonDirective, FloatLabel, Fluid, InputText, Select],
  templateUrl: './profile-form.component.html',
})
export class ProfileFormComponent {
  private locationsService = inject(LocationsService);
  private usersService = inject(UsersService);
  private destroyRef = inject(DestroyRef);
  private randomUsernames: string[] = [];

  readonly initialValue = input<UpdateUserProfileDto | null>(null);
  readonly idPrefix = input.required<string>();
  readonly active = input(true);
  readonly saving = input(false);
  readonly showRandom = input(false);
  readonly submitted = output<UpdateUserProfileDto>();

  protected form = signal(new FormGroup({
    username: new FormControl('', {nonNullable: true, validators: [Validators.required, Validators.minLength(3)]}),
    originCountryCode: new FormControl<string | null>(null),
  }));
  protected availableCountries = signal<CountryDto[]>([]);
  protected countriesState = signal<'idle' | 'loading' | 'ready' | 'error'>('idle');
  protected isLoadingSuggestions = signal(false);
  protected suggestionsError = signal(false);
  private formStatus = toSignal(this.form().statusChanges, {initialValue: this.form().status});

  readonly canSubmit = computed(() =>
    this.formStatus() === 'VALID' && !this.saving() && this.countriesState() === 'ready'
  );

  constructor() {
    effect(() => {
      const value = this.initialValue();
      if (value) {
        this.form().reset({
          username: value.username,
          originCountryCode: value.originCountryCode ?? null,
        });
      }
    });

    effect(() => {
      if (this.active()) {
        untracked(() => this.loadCountries());
      }
    });
  }

  protected loadCountries() {
    if (this.countriesState() === 'loading' || this.countriesState() === 'ready') {
      return;
    }

    this.countriesState.set('loading');
    this.locationsService.getCountries().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({
      next: countries => {
        const code = this.form().controls.originCountryCode.value;
        if (code && !countries.some(country => country.isoCode === code)) {
          countries = [...countries, {isoCode: code, name: code, nativeName: code}];
        }
        this.availableCountries.set(countries);
        this.countriesState.set('ready');
      },
      error: error => {
        console.error('Failed to load available countries:', error);
        this.countriesState.set('error');
      },
    });
  }

  protected async setRandomName() {
    if (this.isLoadingSuggestions()) {
      return;
    }
    this.isLoadingSuggestions.set(true);
    this.suggestionsError.set(false);
    try {
      if (this.randomUsernames.length === 0) {
        this.randomUsernames = await this.usersService.getSuggestedUsernames();
      }
      if (this.randomUsernames.length === 0) {
        throw new Error('No suggested usernames were returned');
      }
      const name = this.randomUsernames[Math.floor(Math.random() * this.randomUsernames.length)];
      this.form().controls.username.setValue(name);
    } catch (error) {
      console.error('Failed to load suggested usernames:', error);
      this.suggestionsError.set(true);
    } finally {
      this.isLoadingSuggestions.set(false);
    }
  }

  protected submit() {
    if (this.form().invalid || this.saving() || this.countriesState() !== 'ready') {
      this.form().markAllAsTouched();
      return;
    }
    this.submitted.emit(this.form().getRawValue());
  }
}
