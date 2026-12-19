namespace StajEvrak.Api.Dtos;

// PUT /api/documents/{id}/manualdata gövdesi. ManualFormData: Ek16Keys anahtarlı JSON nesnesi (metin olarak).
public record UpdateManualDataRequest(string? ManualFormData);