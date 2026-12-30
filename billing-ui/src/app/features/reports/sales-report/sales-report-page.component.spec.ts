
import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { SalesReport } from '../../../core/models/reports.models';
import { MastersService } from '../../../core/services/masters.service';
import { ReportsService } from '../../../core/services/reports.service';
import { SalesReportPageComponent } from './sales-report-page.component';

describe('SalesReportPageComponent', () => {
  const mockReport = {
    fromDate: '2026-12-01',
    toDate: '2026-12-30',
    summary: {
      invoiceCount: 6,
      subTotal: 5899.99,
      cgstTotal: 482.5,
      sgstTotal: 482.5,
      igstTotal: 200,
      grandTotal: 7064.99,
      cancelledInvoiceCount: 1,
      cancelledGrandTotal: 1200,
    },
    dailyTotals: [],
    invoices: {
      items: [],
      page: 1,
      pageSize: 15,
      totalCount: 0,
    },
  } as SalesReport;

  const reportsServiceMock = {
    getSalesReport: () => of(mockReport),
    exportSalesReport: () => of(),
  };

  const mastersServiceMock = {
    getCustomers: () => of({ items: [] }),
  };

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [SalesReportPageComponent],
      providers: [
        { provide: ReportsService, useValue: reportsServiceMock },
        { provide: MastersService, useValue: mastersServiceMock },
      ],
    }).compileComponents();
  });

  it('should display the GST-inclusive grand total in the Grand Total summary card', () => {
    const fixture = TestBed.createComponent(SalesReportPageComponent);

    fixture.detectChanges();

    const cards = Array.from(
      fixture.nativeElement.querySelectorAll('.card'),
    ) as HTMLElement[];

    const grandTotalCard = cards.find((card) =>
      card.textContent?.includes('Grand Total'),
    );

    expect(grandTotalCard).toBeTruthy();
    expect(grandTotalCard?.textContent).toContain('7,064.99');
    expect(grandTotalCard?.textContent).not.toContain('5,899.99');
  });
});
