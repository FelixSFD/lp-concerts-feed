import {ComponentFixture, TestBed} from '@angular/core/testing';
import {of} from 'rxjs';
import {ManageConcertsPageComponent} from './manage-concerts-page.component';

describe('ManageConcertsPageComponent', () => {
  let component: ManageConcertsPageComponent;
  let fixture: ComponentFixture<ManageConcertsPageComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ManageConcertsPageComponent],
      providers: [{
        useValue: {getFilteredConcerts: () => of([])},
      }],
    }).compileComponents();

    fixture = TestBed.createComponent(ManageConcertsPageComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });
});
