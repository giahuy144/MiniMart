import { HttpClient } from '@angular/common/http';
import { Injectable, inject } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ApiResponse } from '../models/api-response.model';

export interface ChatbotReply {
  answer: string;
  elapsed_s: number;
  tools?: string[];
}

/**
 * Gọi HTTP bridge local của `chatbot-lab` (proxy `/chatbot-api` -> localhost:5099).
 * Chỉ dùng cho nhánh test gắn chatbot local vào giao diện.
 */
@Injectable({ providedIn: 'root' })
export class ChatbotApiService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = `${environment.apiUrl}/chatbot-api`;

  ask(message: string): Observable<ApiResponse<ChatbotReply>> {
    return this.http.post<ApiResponse<ChatbotReply>>(`${this.baseUrl}/chat`, { message });
  }
}
