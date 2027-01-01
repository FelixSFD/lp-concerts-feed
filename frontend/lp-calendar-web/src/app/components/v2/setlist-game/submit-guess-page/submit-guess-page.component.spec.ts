import { ComponentFixture, TestBed } from '@angular/core/testing';
import { SubmitGuessPageComponent } from './submit-guess-page.component';

describe('SubmitGuessPageComponent', () => {
  let component: SubmitGuessPageComponent;
  let fixture: ComponentFixture<SubmitGuessPageComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [SubmitGuessPageComponent]
    })
      .compileComponents();

    fixture = TestBed.createComponent(SubmitGuessPageComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });
});
