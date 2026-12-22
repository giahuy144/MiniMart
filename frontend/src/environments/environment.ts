export const environment = {
  production: false,
  // Set to false to exercise AuthService through ApiGateway during integration work.
  demoMode: false,
  // Gọi qua `/api` cùng origin để dev server proxy sang API Gateway (hoạt động cả HTTP và HTTPS/IP LAN).
  apiUrl: ''
};
