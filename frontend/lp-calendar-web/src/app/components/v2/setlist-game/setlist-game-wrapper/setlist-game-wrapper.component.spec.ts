import { ComponentFixture, TestBed } from '@angular/core/testing';
import { SetlistGameWrapperComponent } from './setlist-game-wrapper.component';

describe('SetlistGameWrapperComponent', () => {
  let component: SetlistGameWrapperComponent;
  let fixture: ComponentFixture<SetlistGameWrapperComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [SetlistGameWrapperComponent]
    })
      .compileComponents();

    fixture = TestBed.createComponent(SetlistGameWrapperComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });
});
