resource "google_pubsub_topic" "upload_video_dlq" {
  name    = "processamento-upload-video-atualizado-dlq"
  project = var.project_id

  message_storage_policy {
    allowed_persistence_regions = [var.region]
  }

  labels = {
    service = "processamento-service"
    purpose = "dlq"
  }
}

resource "google_pubsub_topic" "cancelamento_dlq" {
  name    = "processamento-cancelamento-solicitado-dlq"
  project = var.project_id

  message_storage_policy {
    allowed_persistence_regions = [var.region]
  }

  labels = {
    service = "processamento-service"
    purpose = "dlq"
  }
}

resource "google_pubsub_subscription" "upload_video_atualizado" {
  name    = "processamento-upload-video-atualizado"
  project = var.project_id
  topic   = local.topic_upload_video_atualizado
  filter  = "attributes.etapa = \"persistencia\" AND attributes.resultado = \"sucesso\""

  ack_deadline_seconds = 60

  retry_policy {
    minimum_backoff = "10s"
    maximum_backoff = "600s"
  }

  dead_letter_policy {
    dead_letter_topic     = google_pubsub_topic.upload_video_dlq.id
    max_delivery_attempts = var.pubsub_max_delivery_attempts
  }

  expiration_policy {
    ttl = ""
  }

  labels = {
    service = "processamento-service"
  }
}

resource "google_pubsub_subscription" "cancelamento_solicitado" {
  name    = "processamento-cancelamento-solicitado"
  project = var.project_id
  topic   = local.topic_cancelamento_solicitado

  ack_deadline_seconds = 30

  retry_policy {
    minimum_backoff = "10s"
    maximum_backoff = "600s"
  }

  dead_letter_policy {
    dead_letter_topic     = google_pubsub_topic.cancelamento_dlq.id
    max_delivery_attempts = var.pubsub_max_delivery_attempts
  }

  expiration_policy {
    ttl = ""
  }

  labels = {
    service = "processamento-service"
  }
}

resource "google_pubsub_topic_iam_member" "processamento_publisher" {
  topic   = local.topic_processamento_video_atualizado
  role    = "roles/pubsub.publisher"
  member  = local.runtime_sa_member
  project = var.project_id
}

resource "google_pubsub_topic_iam_member" "cancelamento_publisher" {
  topic   = local.topic_cancelamento_solicitado
  role    = "roles/pubsub.publisher"
  member  = local.runtime_sa_member
  project = var.project_id
}

resource "google_pubsub_subscription_iam_member" "upload_subscriber" {
  subscription = google_pubsub_subscription.upload_video_atualizado.name
  role         = "roles/pubsub.subscriber"
  member       = local.runtime_sa_member
  project      = var.project_id
}

resource "google_pubsub_subscription_iam_member" "cancelamento_subscriber" {
  subscription = google_pubsub_subscription.cancelamento_solicitado.name
  role         = "roles/pubsub.subscriber"
  member       = local.runtime_sa_member
  project      = var.project_id
}

resource "google_pubsub_topic_iam_member" "upload_dlq_pubsub_publisher" {
  topic   = google_pubsub_topic.upload_video_dlq.name
  role    = "roles/pubsub.publisher"
  member  = local.pubsub_service_agent
  project = var.project_id
}

resource "google_pubsub_topic_iam_member" "cancelamento_dlq_pubsub_publisher" {
  topic   = google_pubsub_topic.cancelamento_dlq.name
  role    = "roles/pubsub.publisher"
  member  = local.pubsub_service_agent
  project = var.project_id
}

resource "google_pubsub_subscription_iam_member" "upload_pubsub_subscriber" {
  subscription = google_pubsub_subscription.upload_video_atualizado.name
  role         = "roles/pubsub.subscriber"
  member       = local.pubsub_service_agent
  project      = var.project_id
}

resource "google_pubsub_subscription_iam_member" "cancelamento_pubsub_subscriber" {
  subscription = google_pubsub_subscription.cancelamento_solicitado.name
  role         = "roles/pubsub.subscriber"
  member       = local.pubsub_service_agent
  project      = var.project_id
}
