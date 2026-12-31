terraform {
  required_version = ">= 1.5"

  required_providers {
    docker = {
      source  = "kreuzwerker/docker"
      version = "~> 4.7"
    }
  }
}

# The provider talks to the Docker daemon of the target host over SSH: the containers are created there,
# never on the machine that runs Terraform.
provider "docker" {
  host     = var.docker_host
  ssh_opts = var.ssh_opts

  # Only needed while the image is private. The token is passed by TF_VAR_registry_token and stored nowhere on the host.
  dynamic "registry_auth" {
    for_each = var.registry_token == "" ? [] : [1]
    content {
      address  = "ghcr.io"
      username = var.registry_username
      password = var.registry_token
    }
  }
}
