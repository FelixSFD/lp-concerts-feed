import {HttpErrorResponse} from '@angular/common/http';
import {Component, inject, signal} from '@angular/core';
import {takeUntilDestroyed} from '@angular/core/rxjs-interop';
import {ProblemDetailsDto, UserDto} from '../../../../../modules/lpshows-api/v3';
import {UsersService} from '../../../../../services/users.service';
import {Toast} from 'primeng/toast';
import {MessageService} from 'primeng/api';
import {ButtonDirective} from 'primeng/button';
import {ButtonGroup} from 'primeng/buttongroup';
import {Card} from 'primeng/card';
import {TableLazyLoadEvent, TableModule} from 'primeng/table';
import {RouterLink} from '@angular/router';
import {catchError, EMPTY, finalize, Subject, switchMap, tap, timer} from 'rxjs';

@Component({
  selector: 'app-manage-users-page',
  imports: [
    Toast,
    ButtonDirective,
    ButtonGroup,
    Card,
    TableModule,
    RouterLink,
  ],
  templateUrl: './manage-users-page.component.html',
  styleUrl: './manage-users-page.component.css',
})
export class ManageUsersPageComponent {
  private usersService = inject(UsersService);
  private messageService = inject(MessageService);
  private lazyLoad = new Subject<{username: string | undefined; limit: number; skip: number}>();

  protected users = signal<UserDto[]>([]);
  protected isLoading = signal(false);
  protected totalUsers = signal(0);

  constructor() {
    this.lazyLoad.pipe(
      switchMap(request => {
        this.isLoading.set(true);
        return timer(300).pipe(
          switchMap(() => this.usersService.getUsers(request.username, request.limit, request.skip)),
          tap(result => {
            this.users.set(result.users ?? []);
            this.totalUsers.set(result.metadata?.totalElements ?? 0);
          }),
          catchError((err: unknown) => {
            console.warn('Failed to load users:', err);
            const problem: ProblemDetailsDto | undefined = err instanceof HttpErrorResponse ? err as unknown as ProblemDetailsDto : undefined;
            this.users.set([]);
            this.totalUsers.set(0);
            this.messageService.add({
              severity: 'error',
              summary: 'Could not load users!',
              detail: problem?.detail ?? problem?.title ?? 'Please try again.',
            });
            return EMPTY;
          }),
          finalize(() => this.isLoading.set(false)),
        );
      }),
      takeUntilDestroyed(),
    ).subscribe();
  }

  protected onUsersLazyLoad(event: TableLazyLoadEvent) {
    const filter = event.filters?.['username'];
    const value: unknown = Array.isArray(filter) ? filter[0]?.value : filter?.value;
    this.lazyLoad.next({
      username: typeof value === 'string' && value.trim() ? value.trim() : undefined,
      limit: event.rows ?? 25,
      skip: event.first ?? 0,
    });
  }
}
