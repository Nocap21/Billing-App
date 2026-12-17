import { Component, computed, input, output } from '@angular/core';

@Component({
  selector: 'app-pagination-bar',
  standalone: true,
  template: `
    @if (totalCount() > 0) {
      <div class="d-flex flex-wrap justify-content-between align-items-center mt-3 gap-2">
        <span class="text-muted small">
          Showing {{ startItem() }}–{{ endItem() }} of {{ totalCount() }}
        </span>
        <nav aria-label="Pagination">
          <ul class="pagination pagination-sm mb-0">
            <li class="page-item" [class.disabled]="page() <= 1">
              <button
                type="button"
                class="page-link"
                [disabled]="page() <= 1"
                (click)="pageChange.emit(page() - 1)"
              >
                Previous
              </button>
            </li>
            <li class="page-item disabled">
              <span class="page-link">Page {{ page() }} of {{ totalPages() }}</span>
            </li>
            <li class="page-item" [class.disabled]="page() >= totalPages()">
              <button
                type="button"
                class="page-link"
                [disabled]="page() >= totalPages()"
                (click)="pageChange.emit(page() + 1)"
              >
                Next
              </button>
            </li>
          </ul>
        </nav>
      </div>
    }
  `,
})
export class PaginationBarComponent {
  readonly page = input.required<number>();
  readonly pageSize = input.required<number>();
  readonly totalCount = input.required<number>();
  readonly pageChange = output<number>();

  readonly totalPages = computed(() =>
    Math.max(1, Math.ceil(this.totalCount() / this.pageSize())),
  );

  readonly startItem = computed(() => (this.page() - 1) * this.pageSize() + 1);

  readonly endItem = computed(() =>
    Math.min(this.totalCount(), this.page() * this.pageSize()),
  );
}
