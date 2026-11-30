import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { ApiService } from './api.service';
import { CHECK_EVERY_MS, NewOrdersService } from './new-orders.service';

const order = (id: string) => ({ id, orderNumber: 'ORD-' + id, storeName: 'Belapur' });

function watch(...answers: ({ items: ReturnType<typeof order>[]; canOperate?: boolean } | 'fail')[]) {
  let at = 0;
  const get = vi.fn(() => {
    const answer = answers[Math.min(at++, answers.length - 1)];
    return answer === 'fail' ? throwError(() => ({ message: 'down' })) : of({ success: true, data: answer });
  });
  TestBed.resetTestingModule();
  TestBed.configureTestingModule({ providers: [{ provide: ApiService, useValue: { get } }] });
  const service = TestBed.inject(NewOrdersService);
  const chime = vi.spyOn(service, 'chime').mockImplementation(() => {});
  return { service, get, chime };
}

describe('new order alerts', () => {
  beforeEach(() => { localStorage.clear(); vi.useFakeTimers(); document.title = 'Console'; });
  afterEach(() => vi.useRealTimers());

  it('says nothing about orders already waiting, then announces each new one once', () => {
    const { service, get, chime } = watch({ items: [order('1')] }, { items: [order('2'), order('1')] }, { items: [order('2'), order('1')] });

    service.start();
    expect(chime).not.toHaveBeenCalled();
    vi.advanceTimersByTime(CHECK_EVERY_MS * 2);

    expect(get).toHaveBeenCalledWith('/orders/paged', { params: { status: ['Pending'], pageSize: 20 } });
    expect(chime).toHaveBeenCalledTimes(1);
    expect(service.arrived()).toEqual([{ id: '2', orderNumber: 'ORD-2', store: 'Belapur' }]);
    expect(document.title).toBe('(1) Console');
    service.stop();
    expect(document.title).toBe('Console');
  });

  it('drops an order from the banner once someone has answered it', () => {
    const { service } = watch({ items: [] }, { items: [order('1')] }, { items: [] });
    service.start();
    vi.advanceTimersByTime(CHECK_EVERY_MS * 2);

    expect(service.arrived()).toEqual([]);
    service.stop();
  });

  it('stays quiet for an account that may only look, and when the sound is switched off', () => {
    const looking = watch({ items: [], canOperate: false }, { items: [order('1')], canOperate: false });
    looking.service.start();
    vi.advanceTimersByTime(CHECK_EVERY_MS);
    expect(looking.chime).not.toHaveBeenCalled();
    expect(looking.service.arrived()).toEqual([]);
    looking.service.stop();

    const muted = watch({ items: [] }, { items: [order('1')] });
    muted.service.toggleSound();
    muted.service.start();
    vi.advanceTimersByTime(CHECK_EVERY_MS);
    expect(muted.chime).not.toHaveBeenCalled();
    expect(muted.service.arrived()).toHaveLength(1);
    expect(localStorage.getItem('qc-order-sound')).toBe('off');
    muted.service.stop();
  });

  it('carries on after the server could not be reached', () => {
    const { service, chime } = watch({ items: [] }, 'fail', { items: [order('1')] });
    service.start();
    vi.advanceTimersByTime(CHECK_EVERY_MS * 2);

    expect(chime).toHaveBeenCalledTimes(1);
    service.stop();
  });
});
