\# Philips Hue API v2 Control for Crestron (4-Series)



Two-way local HTTPS control and real-time feedback module for Philips Hue Bridge systems using the \*\*Philips Hue CLIP API v2\*\* on \*\*Crestron 4-Series\*\* control processors.



\## Features

\- \*\*Full Hue v2 Resource Coverage:\*\* Control and monitor individual lights, rooms, zones, standard scenes, and smart scenes over local HTTPS.

\- \*\*Bridge Pairing \& Token Authentication:\*\* Built-in link-button pairing workflow to generate and store the local `hue-application-key` directly from SIMPL Windows.

\- \*\*Real-Time Status Feedback:\*\* Tracks power state, brightness, color/color temperature, and active scene states without relying on legacy v1 polling.

\- \*\*Multi-Bridge \& Modular Architecture:\*\* Core bridge client paired with dedicated child modules for rooms/zones, lights, and scene recall.



\## Repository Structure

\- `src/` — SIMPL# C# library source code and Visual Studio solution/project files.

\- `simpl/` — SIMPL+ wrapper modules (`.usp`), demo/test program (`.smw`), and precompiled `.zip` distribution package.

\- `docs/` — Module signal/parameter reference and setup instructions.



\## Installation

1\. Download the archive from the `simpl/` directory (or the \[\*\*Releases\*\*](../../releases) tab).

2\. Extract the `.clz` and `.usp` files into your SIMPL Windows project directory (or your `Usrsplus` folder).

3\. Add the Core Bridge module to your 4-Series program, enter the Hue Bridge IP address, press the physical link button on the Hue Bridge, and pulse `Pair` to generate your application key.

4\. Link child Room, Zone, Light, and Scene modules using the matching Bridge ID, and refer to `docs/` or F1 help (`#HELP\_BEGIN`) for full signal details.



\## License

Distributed under the MIT License. See `LICENSE` for details.

