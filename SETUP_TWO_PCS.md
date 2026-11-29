# Using Tea Estate on two PCs (same network, at the same time)

One PC is the **server PC**: it runs MySQL and keeps all the data. Both PCs run the Tea Estate program and connect to that
MySQL. Anything saved on one PC appears on the other within about 4 seconds, and neither PC can overwrite the other's work
by copying files.

## What each PC needs
* **Server PC:** MySQL + the .NET 8 SDK (to build and run the program).
* **Other PC:** nothing - only Windows 10/11 (64-bit). No MySQL, no .NET, no installer. It just needs to reach the server PC on the network.

## A. Server PC (one time)
1. Make sure MySQL is installed and running.
2. Open `setup_mysql_server.sql`, put your own password in place of `CHANGE_THIS_PASSWORD`, and run it as `root`
   (HeidiSQL / phpMyAdmin / mysql command line). It creates the database `estatedb` and the user `tea`.
3. Let the other PC reach MySQL:
   * In MySQL's `my.ini`, if there is a line `bind-address = 127.0.0.1`, change it to `bind-address = 0.0.0.0`
     (if there is no bind-address line, leave it), then restart MySQL.
   * Open the Windows firewall for MySQL - in a Command Prompt **run as Administrator**:
     `netsh advfirewall firewall add rule name="MySQL 3306" dir=in action=allow protocol=TCP localport=3306`
4. Find the server PC's address: Command Prompt, type `ipconfig`, note the "IPv4 Address" (like 192.168.1.10).
   In your router, give this PC a fixed address (DHCP reservation) so the number never changes.
5. Double-click `run.bat` to start the program. On the connection screen type: Server `localhost`, Port `3306`,
   Database `estatedb`, User `tea`, your password, then **Connect**.
   The first time, it asks to load your October 2026 data from the bundled file - answer **Yes**.
6. Double-click `publish.bat`. It creates a `publish` folder with a stand-alone `TeaEstate.exe` (about 1-2 minutes; needs internet once).

## B. The other PC (nothing to install)
1. Copy the whole `publish` folder from the server PC (USB stick, or a shared folder) to the other PC, for example to `C:\TeaEstate`.
2. Double-click `TeaEstate.exe`. On the connection screen type: Server = the server PC's address (e.g. `192.168.1.10`),
   Port `3306`, Database `estatedb`, User `tea`, the same password, then **Connect**. It opens with the same data.
3. Windows may show "Windows protected your PC" the first time (the program is not code-signed): click **More info -> Run anyway**.

If you later change the program, run `publish.bat` again and copy the new `publish` folder over the old one.
Your data is not touched - it stays in MySQL on the server PC.

## Using a different database name
The database is called `estatedb`. If this PC was already set up with the old name `tea_estate`, open **More > Connection / database settings**, type `estatedb` and choose **Yes** to copy your data across. To use any other name, open **More > Connection / database settings**, type the new
name and choose **Yes** to copy your data into it (on the server PC, and then type the same name on the other PC). If you want the
new name created in advance, change `estatedb` in `setup_mysql_server.sql` before running it.

## Good to know
* The server PC must be switched on, with MySQL running, whenever either PC uses the program.
* If the network drops, the status bar turns red; it reconnects by itself when the server is reachable again.
* A screen refreshes itself only when you are not typing in a cell, so nobody's typing is lost.
* If two people edit the very same cell at the same moment, the last one saved wins.
* **Backup** (top bar) saves everything to one `.db` file; do it regularly. **Restore** replaces all data with a backup.
* **Connection** (top bar) changes the server address later. Keep the password private - anyone on your network who knows
  it can reach the data.
