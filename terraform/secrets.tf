locals {
  connection_string = join(";", [
    "Host=127.0.0.1",
    "Port=5432",
    "Database=${local.db_name}",
    "Username=${local.db_user}",
    "Password=${random_password.app.result}",
    "Maximum Pool Size=4",
  ])

  keda_postgres_connection = format(
    "postgresql://%s:%s@%s:5432/%s?sslmode=require",
    urlencode(local.db_user),
    urlencode(random_password.app.result),
    google_sql_database_instance.main.private_ip_address,
    urlencode(local.db_name),
  )

  app_config = jsonencode({
    ConnectionStrings__DefaultConnection = local.connection_string
    Keda__PostgresConnectionString       = local.keda_postgres_connection
  })
}

resource "google_secret_manager_secret" "app_config" {
  secret_id = "processamento-service-app-config"
  project   = var.project_id

  labels = {
    service = "processamento-service"
  }

  replication {
    auto {}
  }
}

resource "google_secret_manager_secret_version" "app_config" {
  secret      = google_secret_manager_secret.app_config.id
  secret_data = local.app_config

  depends_on = [google_sql_provision_script.grants]
}
