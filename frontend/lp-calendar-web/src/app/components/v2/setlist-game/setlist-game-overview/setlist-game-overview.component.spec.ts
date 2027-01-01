import { ComponentFixture, TestBed } from '@angular/core/testing';
import { SetlistGameOverviewComponent } from './setlist-game-overview.component';

describe('SetlistGameOverviewComponent', () => {
  let component: SetlistGameOverviewComponent;
  let fixture: ComponentFixture<SetlistGameOverviewComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [SetlistGameOverviewComponent]
    })
      .compileComponents();

    fixture = TestBed.createComponent(SetlistGameOverviewComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });
});
