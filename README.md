# Enterprise SMaRT Transfer

Enterprise SMaRT Transfer is a lightweight, enterprise-grade file transfer application designed to automate data movement from client premises to SFTP servers. The application provides a web-based management interface while running as a background service to ensure continuous, reliable data transfers.

## What Enterprise SMaRT Transfer Does

Enterprise SMaRT Transfer automates the process of:
- Extracting data from PostgreSQL databases or monitoring file systems
- Converting database query results to CSV format
- Transferring files securely to SFTP destinations
- Scheduling transfers to run automatically at specified intervals
- Monitoring transfer status and logging all activities

The application is designed to run continuously in the background, automatically executing configured transfer jobs according to their schedules.

## System Requirements

- **Operating System**: Windows 10/11, Linux (Ubuntu 20.04+), or macOS 10.15+
- **Runtime**: .NET 8.0 SDK (required to build and run the application)
- **Memory**: Minimum 512MB RAM, recommended 1GB or more
- **Disk Space**: 100MB for application files, plus additional space for temporary files during transfers
- **Network**: Outbound internet access for SFTP connections (typically port 22)

## Installation and Build Instructions

### Windows (recommended for current binaries)

1. Go to the [GitHub Releases page](https://github.com/anshilawania/Enterprise-Smart-Transfer/releases).
2. Download the latest **Windows** release package: `SMaRT-Transfer-windows-x64.zip`.
3. Create a dedicated folder for Enterprise SMaRT Transfer, for example: `C:\Program Files\SMaRT-Transfer\`.
4. Extract the ZIP file into that folder.
5. To start the web interface manually, run `SMaRTTransfer.Web.exe` from the extracted folder (see **Running the Web executable** below).

> **Note**: The CLI project (`SMaRTTransfer.CLI`) is the intended long‑term entry point for running Enterprise SMaRT Transfer as a service, but it is **not yet feature‑complete**. For now, the recommended way to run the application is via the `SMaRTTransfer.Web` executable.

### macOS and Linux – build from source

#### 1. Install prerequisites

- Install the **.NET 8 SDK** from the official .NET download page.
- Ensure `git` is installed.

#### 2. Clone the repository

```bash
git clone https://github.com/anshilawania/Enterprise-Smart-Transfer.git
cd Enterprise-Smart-Transfer
```

#### 3. Build the Web project

```bash
cd src/SMaRTTransfer.Web
dotnet build -c Release
```

#### 4. Run the Web project

```bash
dotnet run -c Release
```

By default, the application will bind to the URL configured in `appsettings.json` (typically `http://localhost:9876`) and serve both the API and the web UI.

### Accessing the Web Interface

Once the application is running, you'll see a message indicating the service has started. The web interface will be available at:

```
http://localhost:9876
```

Open this URL in your web browser to access the Enterprise SMaRT Transfer management interface.

## Documentation

- **User Guide**: See [`docs/user_guide.docx`](docs/user_guide.md) for a step‑by‑step walkthrough of configuring connections, transfer jobs, and testing transfers, including screenshots.

## Initial Configuration

### Setting Up Connections

Before creating transfer jobs, you need to configure your data sources and destinations:

1. **Open the web interface** at `http://localhost:9876`
2. **Navigate to the Connections tab**
3. **Add a Source Connection**:
   - For PostgreSQL databases: Provide host, port, database name, username, and password
   - For file system monitoring: Specify the folder path and file patterns to monitor
4. **Add a Destination Connection**:
   - Provide SFTP server details: hostname, port, username, password (or SSH key)
   - Specify the remote folder path where files should be uploaded

### Creating Your First Transfer Job

1. **Navigate to the Transfer Jobs tab**
2. **Click "Create New Job"**
3. **Configure the job**:
   - **Job Name**: Give your job a descriptive name
   - **Source**: Select your configured source connection
   - **Destination**: Select your configured SFTP destination
   - **Query/Pattern**: 
     - For database sources: Enter the SQL query to extract data
     - For file sources: Specify file patterns to monitor
   - **Schedule**: Choose when the transfer should run:
     - Manual: Run only when triggered manually
     - Daily: Run once per day at a specified time
     - Weekly: Run on specific days of the week
     - Monthly: Run on specific dates each month
     - Watch for Changes: Monitor files and transfer when changes are detected

4. **Save the job** - it will automatically be enabled and scheduled

### Testing Your Configuration

1. **Test Connections**: Use the "Test" button next to each connection to verify they work properly
2. **Run a Manual Transfer**: Create a test job with manual scheduling and run it to verify everything works
3. **Check Logs**: Monitor the Logs tab to see transfer activity and troubleshoot any issues

## Running as a Background Service

For continuous operation, Enterprise SMaRT Transfer should run as a background service. This ensures transfers happen automatically even when no one is logged in.

### Windows Service Installation

1. Open PowerShell as Administrator
2. Navigate to the Enterprise SMaRT Transfer folder
3. Install as a Windows service:
   ```powershell
   sc.exe create "SMaRTTransfer" binPath="C:\Program Files\SMaRT-Transfer\SMaRTTransfer.CLI.exe" start=auto DisplayName="Enterprise SMaRT Transfer Service"
   sc.exe start "SMaRTTransfer"
   ```

### Linux systemd Service

1. Create a service file:
   ```bash
   sudo nano /etc/systemd/system/smart-transfer.service
   ```

2. Add the following content:
   ```ini
   [Unit]
   Description=Enterprise SMaRT Transfer Service
   After=network.target

   [Service]
   Type=notify
   ExecStart=/opt/smart-transfer/SMaRTTransfer.CLI
   WorkingDirectory=/opt/smart-transfer
   User=smart-transfer
   Restart=always
   RestartSec=10

   [Install]
   WantedBy=multi-user.target
   ```

3. Enable and start the service:
   ```bash
   sudo systemctl daemon-reload
   sudo systemctl enable smart-transfer.service
   sudo systemctl start smart-transfer.service
   ```

### macOS LaunchDaemon

1. Create a launch daemon plist file:
   ```bash
   sudo nano /Library/LaunchDaemons/com.smarttransfer.daemon.plist
   ```

2. Add the following content:
   ```xml
   <?xml version="1.0" encoding="UTF-8"?>
   <!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
   <plist version="1.0">
   <dict>
       <key>Label</key>
       <string>com.smarttransfer.daemon</string>
       <key>ProgramArguments</key>
       <array>
           <string>/Applications/SMaRT-Transfer/SMaRTTransfer.CLI</string>
       </array>
       <key>RunAtLoad</key>
       <true/>
       <key>KeepAlive</key>
       <true/>
   </dict>
   </plist>
   ```

3. Load the daemon:
   ```bash
   sudo launchctl load /Library/LaunchDaemons/com.smarttransfer.daemon.plist
   ```

## Running on Startup (Windows Task Scheduler for Web Executable)

For many deployments, especially when using the current Web entry point, the simplest way to keep Enterprise SMaRT Transfer running on Windows is to configure the `SMaRTTransfer.Web.exe` executable to start automatically with Windows using **Task Scheduler**.

### Configure Task Scheduler for `SMaRTTransfer.Web.exe`

1. **Prepare the Web executable**
   - If using a release: ensure `SMaRTTransfer.Web.exe` resides in a permanent folder (for example, `C:\Program Files\SMaRT-Transfer\`).
   - If building from source: run `dotnet publish -c Release -r win-x64 -p:PublishSingleFile=true` in `src/SMaRTTransfer.Web`, then copy the published output to a permanent folder.

2. **Open Task Scheduler**
   - Press **Win + R**, type `taskschd.msc`, and press **Enter**.

3. **Create a new task**
   - In the **Actions** pane, select **Create Task…**.
   - On the **General** tab:
     - Set **Name** to something like `Enterprise SMaRT Transfer Web`.
     - Choose **Run whether user is logged on or not**.
     - Check **Run with highest privileges**.

4. **Set an “At startup” trigger**
   - Go to the **Triggers** tab and click **New…**.
   - Set **Begin the task** to **At startup**.
   - Click **OK**.

5. **Configure the action**
   - Go to the **Actions** tab and click **New…**.
   - Set **Action** to **Start a program**.
   - In **Program/script**, browse to and select `SMaRTTransfer.Web.exe`.
   - Optionally set **Start in (optional)** to the folder containing `SMaRTTransfer.Web.exe`.
   - Click **OK**.

6. **Optional: Adjust conditions and settings**
   - On the **Conditions** tab, adjust power/network conditions as needed (for example, uncheck **Start the task only if the computer is on AC power** if desired).
   - On the **Settings** tab, enable **Allow task to be run on demand** and configure retry options (e.g. restart the task if it fails).

7. **Save and test the task**
   - Click **OK** to save the task and provide administrator credentials if prompted.
   - Right‑click the new task and select **Run** to confirm:
     - `SMaRTTransfer.Web.exe` starts successfully.
     - The web UI is available at the configured URL (typically `http://localhost:9876`).


## Command Line Operations

Enterprise SMaRT Transfer also supports command-line operations for administrative tasks:

```bash
# Test all configured connections
SMaRTTransfer.CLI test

# Initialize/update the database
SMaRTTransfer.CLI migrate

# List all transfer jobs
SMaRTTransfer.CLI list-jobs

# Run a specific job manually
SMaRTTransfer.CLI run-job <job-id>

# Display help
SMaRTTransfer.CLI --help
```

## Configuration Options

The application behavior can be customized by editing the `appsettings.json` file:

- **Web Interface Port**: Change the port from 9876 to another value
- **Transfer Concurrency**: Adjust how many transfers can run simultaneously
- **Timeout Settings**: Configure transfer timeout limits
- **Logging Levels**: Adjust the verbosity of log output
- **Database Location**: Change where the configuration database is stored

Important: Restart the application after making configuration changes.

## Understanding Transfer Behavior

### Automatic Execution
- Enterprise SMaRT Transfer must remain running for scheduled transfers to execute automatically
- The application continuously monitors schedules and triggers jobs at the appropriate times
- File watching jobs monitor the filesystem in real-time for changes

### File Naming
- Database query results are automatically saved as CSV files
- File names can include date/time variables for unique naming
- Files are temporarily stored locally before being transferred to the SFTP destination

### Error Handling
- Failed transfers are automatically retried according to configured retry settings
- All transfer attempts are logged for troubleshooting
- Email notifications can be configured for transfer failures (if SMTP is configured)

## Troubleshooting

### Common Issues

**Application won't start**
- Ensure .NET 8.0 runtime is installed (usually included in release packages)
- Check that port 9876 is not already in use by another application
- Verify the application has permission to create files in its directory

**Cannot connect to data sources**
- Verify network connectivity to database/SFTP servers
- Check firewall settings allow outbound connections
- Confirm credentials are correct and accounts have necessary permissions

**Transfers are not running automatically**
- Ensure the application is running continuously (not just the web interface)
- Check that jobs are enabled and have valid schedules
- Review logs for error messages about specific jobs

**Web interface is not accessible**
- Confirm the application is running and shows "service started" message
- Try accessing from the same machine first: `http://localhost:9876`
- Check firewall settings if accessing from other machines

### Getting Help

**Log Files**: Check the `logs` folder for detailed error information
- Application logs are stored in `logs/smart-transfer-YYYY-MM-DD.txt`
- Logs include detailed information about transfer attempts and errors

**Configuration Issues**: 
- Verify `appsettings.json` syntax is valid JSON
- Check that all connection strings and paths are correctly formatted
- Ensure the SQLite database file is writable

**Performance Issues**:
- Monitor memory usage during large transfers
- Adjust transfer concurrency settings if system becomes unresponsive
- Consider disk space requirements for temporary files during transfers

## Security Considerations

- **SFTP Credentials**: Stored encrypted in the local database
- **Database Access**: Credentials are stored securely within the application
- **Web Interface**: Accessible only from localhost by default
- **File Permissions**: Ensure appropriate permissions on the application directory
- **Network Security**: Use secure connections (SFTP) for all data transfers

## Support and Updates

For technical support, bug reports, or feature requests:
- **GitHub Issues**: [Report issues](https://github.com/anshilawania/Enterprise-Smart-Transfer/issues)
- **Documentation**: Check the project wiki for additional information
- **Updates**: New releases will be available on the GitHub Releases page

## Important Notes

1. **Keep Enterprise SMaRT Transfer Running**: The application must remain running for automatic transfers to work. Consider installing it as a service for production use.

2. **Monitor Disk Space**: Large database queries or file transfers may require significant temporary disk space.

3. **Network Requirements**: Ensure stable network connectivity to all source and destination systems.

4. **Backup Configuration**: The SQLite database file contains all your configuration. Back it up regularly.

5. **Test Before Production**: Always test transfer jobs manually before relying on automatic schedules.

---

Enterprise SMaRT Transfer provides a reliable, automated solution for data transfer needs. By following this guide, you should be able to set up and configure the application for your specific requirements. Remember to keep the application running continuously for automatic transfers to function properly.