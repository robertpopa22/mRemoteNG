*************
Quick Connect
*************

The Quick Connect functionality of mRemoteNG allows you to quickly connect to a remote host using a variety of network protocols.

Prerequisites
=============
- Knowledge of a DNS host name or IP address
- Knowledge of an appropriate protocol to communicate with remote host

Using Quick Connect
===================

.. tip::

    You can input username and hostname simultaneously when using user@domain as connection string.
    To use a custom port, append it to the hostname as hostname:port.
    You can combine both formats as username@hostname:port.

Enable :menuselection:`View --> Quick Connect Toolbar`. Enter a host, select a
protocol from the dropdown and click the connect arrow. To use a saved entry,
open the link button beside the protocol.

If both bars share the top row, Quick Connect moves below the main menu when
space runs out. Widening the window restores the shared row. A manual placement
is remembered across restarts.

Configuration
=============

Quick connections take most of their configuration from the :doc:`default_connection_properties`.
All default properties are used `except` for:

- Hostname
- Protocol
- Port (the default port for the selected protocol is used unless you enter hostname:port)
