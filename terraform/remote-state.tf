data "terraform_remote_state" "bootstrap" {
  backend = "gcs"

  config = {
    bucket = "fiap-x-vcosta-tfstate"
    prefix = "infra-bootstrap"
  }
}

data "google_project" "current" {
  project_id = var.project_id
}

locals {
  runtime_sa_email  = data.terraform_remote_state.bootstrap.outputs.runtime_service_account_emails["processamento-service"]
  runtime_sa_member = "serviceAccount:${local.runtime_sa_email}"

  topic_upload_video_atualizado        = "upload-video-atualizado"
  topic_processamento_video_atualizado = "processamento-video-atualizado"
  topic_cancelamento_solicitado        = "cancelamento-solicitado"

  pubsub_service_agent = "serviceAccount:service-${data.google_project.current.number}@gcp-sa-pubsub.iam.gserviceaccount.com"
}
