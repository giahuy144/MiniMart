import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { environment } from '../../../environments/environment';
import { ChatbotApiService } from './chatbot-api.service';

describe('ChatbotApiService', () => {
  let service: ChatbotApiService;
  let httpMock: HttpTestingController;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(ChatbotApiService);
    httpMock = TestBed.inject(HttpTestingController);
  });

  afterEach(() => httpMock.verify());

  it('gọi POST /chatbot-api/chat với body message', () => {
    service.ask('Tìm sữa tươi').subscribe((res) => {
      expect(res.success).toBe(true);
      expect(res.data?.answer).toContain('sữa tươi');
      expect(res.data?.tools).toEqual(['search_products']);
    });

    const req = httpMock.expectOne(`${environment.apiUrl}/chatbot-api/chat`);
    expect(req.request.method).toBe('POST');
    expect(req.request.body).toEqual({ message: 'Tìm sữa tươi' });
    req.flush({
      success: true,
      message: 'OK',
      data: { answer: 'Có sữa tươi Vinamilk.', elapsed_s: 1.2, tools: ['search_products'] },
      errors: null,
    });
  });
});
