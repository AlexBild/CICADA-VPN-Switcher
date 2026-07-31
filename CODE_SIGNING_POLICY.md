# Code signing policy

## Service

Free code signing provided by [SignPath.io](https://signpath.io/), certificate
by [SignPath Foundation](https://signpath.org/).

CICADA VPN Switcher release artifacts are built from the public source
repository. Signed releases will use an automated and verifiable build process
connected to the repository. Every signing request requires manual approval.

Releases published before SignPath Foundation acceptance, including `v1.0.0`
and `v1.1.0`, are unsigned. This policy applies to artifacts signed after the
project has been accepted and its SignPath configuration has been activated.

## Team roles

- Committer and reviewer: [AlexBild](https://github.com/AlexBild)
- Approver: [AlexBild](https://github.com/AlexBild)

The approver verifies the source revision, build result, version metadata, and
intended release before approving a signing request.

## Source and releases

- Source repository:
  [AlexBild/CICADA-VPN-Switcher](https://github.com/AlexBild/CICADA-VPN-Switcher)
- Release downloads:
  [GitHub Releases](https://github.com/AlexBild/CICADA-VPN-Switcher/releases)
- Automated builds:
  [GitHub Actions](https://github.com/AlexBild/CICADA-VPN-Switcher/actions)

Only CICADA VPN Switcher artifacts built from this repository may be submitted
for signing through the project's SignPath account.

## Privacy

This program will not transfer any information to other networked systems
unless specifically requested by the user or the person installing or
operating it.

See the complete [privacy policy](PRIVACY.md).
