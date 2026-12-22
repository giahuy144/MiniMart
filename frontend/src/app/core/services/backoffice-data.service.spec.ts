import { TestBed } from '@angular/core/testing';
import { BackofficeDataService } from './backoffice-data.service';

describe('BackofficeDataService', () => {
  let service: BackofficeDataService;

  beforeEach(() => {
    localStorage.clear();
    TestBed.configureTestingModule({});
    service = TestBed.inject(BackofficeDataService);
  });

  it('tạo đơn hàng mới và tăng mã đơn tự động', () => {
    const code = service.nextOrderCode();
    expect(code).toBe('DH00001');

    service.addOrder({
      id: code,
      createdAt: '20/12/2026 13:00',
      customer: 'Khách lẻ',
      paymentLabel: 'Tiền mặt',
      subtotal: 100000,
      discount: 0,
      total: 100000,
      cashGiven: 100000,
      change: 0,
      status: 'Hoàn thành',
      items: [{ id: 'SKU-MILK-01', name: 'Sữa tươi', quantity: 2, price: 50000 }],
    });

    expect(service.orders().length).toBe(1);
    expect(service.orders()[0].id).toBe('DH00001');
    expect(service.nextOrderCode()).toBe('DH00002');
  });

  it('thêm khách hàng mới và cộng điểm/tổng chi tiêu', () => {
    const created = service.addCustomer({
      name: 'Nguyễn Văn Test',
      phone: '0999888777',
      tier: 'Thành viên',
      discountRate: 0,
      points: 10,
      totalSpent: 0,
      active: true,
    });

    service.updateCustomer(created.id, {
      points: created.points + 25,
      totalSpent: 250000,
    });

    const found = service.findCustomerByPhone('0999888777');
    expect(found).toBeTruthy();
    expect(found?.points).toBe(35);
    expect(found?.totalSpent).toBe(250000);
  });

  it('tìm và bật/tắt mã khuyến mãi', () => {
    const mini10 = service.findPromotionByCode('mini10');
    expect(mini10).toBeTruthy();
    expect(mini10?.type).toBe('percent');
    expect(mini10?.value).toBe(10);

    service.updatePromotion(mini10!.id, { active: false });
    expect(service.findPromotionByCode('MINI10')).toBeNull();
  });
});
