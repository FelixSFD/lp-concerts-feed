import { ComponentFixture, TestBed } from '@angular/core/testing';
import { SetlistGameLeaderboardComponent } from './setlist-game-leaderboard.component';

describe('SetlistGameLeaderboardComponent', () => {
  let component: SetlistGameLeaderboardComponent;
  let fixture: ComponentFixture<SetlistGameLeaderboardComponent>;

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [SetlistGameLeaderboardComponent]
    })
      .compileComponents();

    fixture = TestBed.createComponent(SetlistGameLeaderboardComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create', () => {
    expect(component).toBeTruthy();
  });
});
