import { Component, input, output } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { debounceTime, distinctUntilChanged, Subject } from 'rxjs';

@Component({
  selector: 'app-list-filter-bar',
  standalone: true,
  template: `
    <div class="row g-2 mb-3 align-items-center">
      <div class="col-md-6">
        <input
          type="search"
          class="form-control"
          [placeholder]="searchPlaceholder()"
          (input)="onSearchInput($event)"
          aria-label="Search"
        />
      </div>
      <div class="col-md-3">
        <select
          class="form-select"
          aria-label="Filter by status"
          (change)="onStatusChange($event)"
        >
          <option value="all">All statuses</option>
          <option value="true">Active only</option>
          <option value="false">Inactive only</option>
        </select>
      </div>
    </div>
  `,
})
export class ListFilterBarComponent {
  readonly searchPlaceholder = input('Search...');
  readonly searchChange = output<string>();
  readonly isActiveChange = output<boolean | null>();

  private readonly searchSubject = new Subject<string>();

  constructor() {
    this.searchSubject
      .pipe(debounceTime(300), distinctUntilChanged(), takeUntilDestroyed())
      .subscribe((term) => this.searchChange.emit(term));
  }

  onSearchInput(event: Event): void {
    const value = (event.target as HTMLInputElement).value;
    this.searchSubject.next(value);
  }

  onStatusChange(event: Event): void {
    const value = (event.target as HTMLSelectElement).value;
    if (value === 'true') {
      this.isActiveChange.emit(true);
    } else if (value === 'false') {
      this.isActiveChange.emit(false);
    } else {
      this.isActiveChange.emit(null);
    }
  }
}
