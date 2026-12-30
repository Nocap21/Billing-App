import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { AuthService } from '../../../core/services/auth.service';
import { MastersService } from '../../../core/services/masters.service';
import { ItemsPageComponent } from './items-page.component';

describe('ItemsPageComponent', () => {
  const mastersServiceMock = {
    getItems: () => of({ items: [], page: 1, pageSize: 10, totalCount: 0 }),
    getCategories: () =>
      of({
        items: [{ id: 1, name: 'General', isActive: true }],
        page: 1,
        pageSize: 100,
        totalCount: 1,
      }),
    getTaxRates: () =>
      of({
        items: [{ id: 1, name: 'GST', ratePercent: 18, isActive: true }],
        page: 1,
        pageSize: 100,
        totalCount: 1,
      }),
    createItem: vi.fn(() => of({})),
  };

  const authServiceMock = {
    isAdmin: () => true,
  };

  beforeEach(async () => {
    vi.clearAllMocks();

    await TestBed.configureTestingModule({
      imports: [ItemsPageComponent],
      providers: [
        { provide: MastersService, useValue: mastersServiceMock },
        { provide: AuthService, useValue: authServiceMock },
      ],
    }).compileComponents();
  });

  it('should reject a negative reorder level and prevent item creation', () => {
    const fixture = TestBed.createComponent(ItemsPageComponent);
    const component = fixture.componentInstance;

    fixture.detectChanges();
    component.openCreate();

    component.form.patchValue({
      code: 'ITEM-001',
      name: 'Test Item',
      categoryId: 1,
      taxRateId: 1,
      purchasePrice: 100,
      salePrice: 120,
      reorderLevel: -5,
    });

    component.onSubmit();

    expect(component.form.controls.reorderLevel.hasError('min')).toBe(true);
    expect(component.form.invalid).toBe(true);
    expect(mastersServiceMock.createItem).not.toHaveBeenCalled();
  });
});
