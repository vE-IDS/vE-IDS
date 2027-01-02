# vE-IDS spec

We're modeling the FAA's E-IDS for VATSIM, with a more user friendly interface. It's a full-facility thing, so SOPs, restrictions, etc. are configurable per facility.

## What we care about

1. Who's online
2. The status of airports in regards to staffing
3. Aircraft in someone's sector

PIREPs and AIRMETs are not super important for VATSIM. They can come later.

## Who sees what

Think of it as a graph of connected facilities. ZBW does not care what is going on in JAX airspace or F11.

- **Yours:** your facility, its airports and whoever is above you. Always shown.
- **Neighbors:** direct neighbors only. If they're offline, just say so, like "4 neighbors offline".
- **Everyone else:** hidden, but you can search for them.

If someone is covering a closed facility, show who.

## Layout

- **Top:** status bar with your position, the time and how fresh the data is.
- **Side:** airport board with ATIS, weather and staffing. Always there.
- **Rest:** your own tabs, like now.

Red is only for alarms. Offline is gray.

## Status

- **Active:** you're working a position. You can edit shared info for your facility.
- **Observing:** all the info is there, but read only. The status bar says "observing".
- **Inactive:** read only, for planning. The status bar says "inactive".

Your own layout, timers and notes always work.

## Shared stuff

- **Facility notes:** short messages with an author, time and expiry.
- **Flows:** restrictions between facilities. The other side can acknowledge them.
- **Position relief:** a checklist for handing off a position.

## Command line

A basic command line to pull things up fast.

- `BOS I27` pops up the Boston ILS 27 chart.
- An aircraft's callsign or ERAM CID pulls up their flight data, in relation to what you're controlling.

## Per facility config

Each facility sets its own SOPs, charts, links, standing restrictions, airports, neighbors and relief checklist. Smaller facilities get what's above them (ZJX > F11 > MCO) and can add their own. Colors, alarms and navigation are the same everywhere.

If you have vNAS data admin access for a facility, you can edit its config. ATMs, DATMs, TAs and FEs get that from their VATUSA role. They can add other people by hand.

## Data

vNAS is the main source, since that's what controllers control from. The VATSIM feed is the backup. We check both every 30 seconds while someone is connected, and refresh facility data daily.

## Still to figure out

- Where do we get ERAM CIDs? They aren't in the feeds we've checked.
- Where do we get sector boundaries?
- Are we okay under vNAS's terms to use their data?
