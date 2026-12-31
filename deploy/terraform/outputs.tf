output "upstream" {
  description = "Where the reverse proxy reaches the interface."
  value       = "http://${var.published_ip}:${var.published_port}"
}
