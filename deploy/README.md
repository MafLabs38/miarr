# Deploying on a host with a graphics card

Terraform creates the containers on a Docker host over SSH: Miarr, the llama.cpp server with the card, the models, two volumes.

## Prerequisites

- Docker on the target, reachable over SSH; for the card, the NVIDIA container toolkit.
- A reverse proxy **with authentication** in front (Miarr has no user accounts). Make it reach `published_ip:published_port`, and keep that
  address away from the local network. Every container that can reach it reaches Miarr without a password: set `password` if that is not enough.

## Apply

```sh
cd deploy/terraform
cp terraform.tfvars.example terraform.tfvars   # fill it in; it is ignored by git
terraform init
terraform plan
terraform apply
```

The Terraform state holds the password if one is set: keep it private and backed up. To upgrade, change `image_tag` and apply.

## Moving an existing installation

The `miarr-config` volume holds the database and the Telegram sessions. **Never run the same sessions in two places**: Telegram revokes them.

1. Stop the old instance (`docker compose stop miarr`) and keep it stopped.
2. Archive its volume, and keep the archive private:
   `docker run --rm -v <project>_miarr-config:/config -v "$PWD:/backup" alpine tar czf /backup/miarr-config.tgz -C /config .`
3. `terraform apply -target=docker_volume.config`, copy the archive to the target, and unpack it in the volume:
   `docker run --rm -v miarr-config:/config -v "$PWD:/backup" alpine sh -c "tar xzf /backup/miarr-config.tgz -C /config && chown -R 1654:1654 /config"`
4. `terraform apply`, check that the accounts show "Connecté", then delete the archive.
