output "database_name" {
  description = "Nome do database PostgreSQL deste serviço."
  value       = google_sql_database.service.name
}

output "db_user" {
  description = "Usuário SQL da aplicação."
  value       = google_sql_user.app.name
}

output "instance_name" {
  description = "Nome da instância Cloud SQL deste serviço."
  value       = google_sql_database_instance.main.name
}

output "connection_name" {
  description = "Connection name do Cloud SQL (project:region:instance)."
  value       = google_sql_database_instance.main.connection_name
}

output "app_config_secret_id" {
  description = "Secret Manager id do JSON de app config (ConnectionStrings + Keda__PostgresConnectionString)."
  value       = google_secret_manager_secret.app_config.secret_id
}

output "frames_bucket_name" {
  description = "Bucket frio de frames e zip."
  value       = google_storage_bucket.frames.name
}

output "upload_video_subscription_id" {
  description = "Subscription inbox de upload-video-atualizado."
  value       = google_pubsub_subscription.upload_video_atualizado.name
}

output "cancelamento_subscription_id" {
  description = "Subscription inbox de cancelamento-solicitado."
  value       = google_pubsub_subscription.cancelamento_solicitado.name
}

output "upload_video_dlq_topic_id" {
  description = "Tópico DLQ da subscription de upload."
  value       = google_pubsub_topic.upload_video_dlq.name
}

output "cancelamento_dlq_topic_id" {
  description = "Tópico DLQ da subscription de cancelamento."
  value       = google_pubsub_topic.cancelamento_dlq.name
}
