import * as React from 'react';
import { useState, useEffect } from 'react';
import { ICustomListFormProps } from './ICustomListFormProps';
import { SPHttpClient, SPHttpClientResponse } from '@microsoft/sp-http';

export interface IRigListItem {
  Id: number;
  Title: string;
  Address?: string;
  NumberOfRigs?: number;
  NumberOfJackUps?: number;
  NumberOfModus?: number;
  SiteUrl?: { Url: string; Description: string } | string;
}

export interface IFormData {
  Title: string;
  Address: string;
  NumberOfRigs: string;
  NumberOfJackUps: string;
  NumberOfModus: string;
  SiteUrl: string;
}

export const CustomListForm: React.FC<ICustomListFormProps> = (props: ICustomListFormProps): React.ReactElement => {
  const [items, setItems] = useState<IRigListItem[]>([]);
  const [isModalOpen, setIsModalOpen] = useState<boolean>(false);
  const [modalMode, setModalMode] = useState<'add' | 'edit'>('add');
  const [currentId, setCurrentId] = useState<number | null>(null);
  
  const [formData, setFormData] = useState<IFormData>({
    Title: '',
    Address: '',
    NumberOfRigs: '',
    NumberOfJackUps: '',
    NumberOfModus: '',
    SiteUrl: ''
  });
  
  const [status, setStatus] = useState<string>('');
  const [loading, setLoading] = useState<boolean>(true);

  const siteUrl = props.context && props.context.pageContext ? props.context.pageContext.web.absoluteUrl : '';
  const httpClient = props.spHttpClient || (props.context ? (props.context as unknown as { spHttpClient: SPHttpClient }).spHttpClient : null);
  
  const LIST_NAME = 'Fennex_Customer_Rig_Information';

  const fetchItems = async (): Promise<void> => {
    try {
      setLoading(true);
      if (!siteUrl || !httpClient) {
        setStatus('Error: SPFx Context or HttpClient is missing.');
        setLoading(false);
        return;
      }

      const endpoint = `${siteUrl}/_api/web/lists/getByTitle('${LIST_NAME}')/items?$select=Id,Title,Address,NumberOfRigs,NumberOfJackUps,NumberOfModus,SiteUrl`;
      const response: SPHttpClientResponse = await httpClient.get(endpoint, SPHttpClient.configurations.v1);
      
      if (response.ok) {
        const data = await response.json();
        setItems(data.value || []);
        setStatus('');
      } else {
        setStatus('Error loading list data.');
      }
    } catch (error) {
      console.error('Fetch exception:', error);
      setStatus('Exception occurred while fetching data.');
    } finally {
      setLoading(false);
    }
  };

  useEffect(() => {
    fetchItems().catch((err: unknown) => console.error(err));
  }, []);

  const handleOpenModal = (mode: 'add' | 'edit', item?: IRigListItem): void => {
    setModalMode(mode);
    if (mode === 'edit' && item) {
      setCurrentId(item.Id);
      let siteUrlStr = '';
      if (item.SiteUrl) {
        siteUrlStr = typeof item.SiteUrl === 'object' && item.SiteUrl !== null ? (item.SiteUrl.Url || '') : String(item.SiteUrl);
      }

      setFormData({
        Title: item.Title || '',
        Address: item.Address || '',
        NumberOfRigs: item.NumberOfRigs !== undefined && item.NumberOfRigs !== null ? String(item.NumberOfRigs) : '',
        NumberOfJackUps: item.NumberOfJackUps !== undefined && item.NumberOfJackUps !== null ? String(item.NumberOfJackUps) : '',
        NumberOfModus: item.NumberOfModus !== undefined && item.NumberOfModus !== null ? String(item.NumberOfModus) : '',
        SiteUrl: siteUrlStr
      });
    } else {
      setCurrentId(null);
      setFormData({ Title: '', Address: '', NumberOfRigs: '', NumberOfJackUps: '', NumberOfModus: '', SiteUrl: '' });
    }
    setIsModalOpen(true);
  };

  const handleCloseModal = (): void => {
    setIsModalOpen(false);
  };

  const handleChange = (e: React.ChangeEvent<HTMLInputElement>): void => {
    const { name, value } = e.target;
    setFormData((prevData: IFormData) => ({ ...prevData, [name]: value }));
  };
 
const handleSubmit = async (e: React.FormEvent<HTMLFormElement>): Promise<void> => {
    e.preventDefault();
    setStatus('Saving...');

    try {
      if (!httpClient || !siteUrl) {
        throw new Error('HttpClient or SiteUrl is missing.');
      }

      // Base item data payload
      const itemData: Record<string, unknown> = {
        Title: formData.Title,
        Address: formData.Address,
        NumberOfRigs: formData.NumberOfRigs ? Number(formData.NumberOfRigs) : null,
        NumberOfJackUps: formData.NumberOfJackUps ? Number(formData.NumberOfJackUps) : null,
        NumberOfModus: formData.NumberOfModus ? Number(formData.NumberOfModus) : null,
      };

      // Clean SiteUrl payload for odate=nometadata (No __metadata allowed here)
      if (formData.SiteUrl && formData.SiteUrl.trim() !== '') {
        itemData.SiteUrl = {
          Url: formData.SiteUrl,
          Description: formData.SiteUrl
        };
      } else {
        itemData.SiteUrl = null;
      }

      let response: SPHttpClientResponse;

      if (modalMode === 'add') {
        const endpoint = `${siteUrl}/_api/web/lists/getByTitle('${LIST_NAME}')/items`;
        response = await httpClient.post(endpoint, SPHttpClient.configurations.v1, {
          headers: {
            'Accept': 'application/json;odata=nometadata',
            'Content-Type': 'application/json;odata=nometadata'
          },
          body: JSON.stringify(itemData)
        });
      } else {
        const endpoint = `${siteUrl}/_api/web/lists/getByTitle('${LIST_NAME}')/items(${currentId})`;
        response = await httpClient.post(endpoint, SPHttpClient.configurations.v1, {
          headers: {
            'Accept': 'application/json;odata=nometadata',
            'Content-Type': 'application/json;odata=nometadata',
            'IF-MATCH': '*',
            'X-HTTP-METHOD': 'MERGE'
          },
          body: JSON.stringify(itemData)
        });
      }

      if (response.ok) {
        setStatus(modalMode === 'add' ? 'Added successfully!' : 'Updated successfully!');
        await fetchItems();
        setTimeout(() => {
          setIsModalOpen(false);
        }, 1000);
      } else {
        const errorText = await response.text();
        console.error('SharePoint Detailed Error:', errorText);
        let errorMsg = 'Failed to save item.';
        try {
          const errorJson = JSON.parse(errorText);
          if (errorJson.error && errorJson.error.message) {
            errorMsg = errorJson.error.message.value;
          }
        } catch {
          errorMsg = errorText || response.statusText;
        }
        throw new Error(errorMsg);
      }
    } catch (error) {
      const errMessage = error instanceof Error ? error.message : String(error);
      console.error('Submit catch error:', errMessage);
      setStatus(`Error: ${errMessage}`);
    }
  };


 

  const handleDelete = async (id: number): Promise<void> => {
    if (!window.confirm('Are you sure you want to delete this entry?')) return;

    try {
      if (!httpClient || !siteUrl) return;

      const endpoint = `${siteUrl}/_api/web/lists/getByTitle('${LIST_NAME}')/items(${id})`;
      const response: SPHttpClientResponse = await httpClient.post(endpoint, SPHttpClient.configurations.v1, {
        headers: {
          'IF-MATCH': '*',
          'X-HTTP-METHOD': 'DELETE'
        }
      });

      if (response.ok) {
        await fetchItems();
      } else {
        alert('Failed to delete item.');
      }
    } catch (error) {
      console.error('Delete error:', error);
      alert('Failed to delete item.');
    }
  };

  return (
    <div style={{ padding: '15px', fontFamily: 'Arial, sans-serif' }}>
      <h2>Customer Rig Information</h2>
      <p>Manage your customer rig details below.</p>

      {/* New Form Button */}
      <button 
        type="button"
        onClick={() => handleOpenModal('add')}
        style={{ padding: '8px 16px', background: '#0078d4', color: '#fff', border: 'none', cursor: 'pointer', marginBottom: '15px', fontSize: '14px' }}>
        + New Form
      </button>

      {/* Status or Error Display */}
      {status && (
        <p style={{ fontSize: '13px', color: status.indexOf('Error') >= 0 || status.indexOf('Exception') >= 0 ? 'red' : 'green', fontWeight: 'bold' }}>
          {status}
        </p>
      )}

      {loading ? (
        <p>Loading data from SharePoint list...</p>
      ) : (
        <div style={{ width: '100%', overflowX: 'auto' }}>
          <table style={{ width: '100%', minWidth: '900px', borderCollapse: 'collapse', border: '1px solid #ccc' }}>
            <thead>
              <tr style={{ background: '#f2f2f2', textAlign: 'left' }}>
                <th style={{ padding: '10px', border: '1px solid #ccc', width: '15%' }}>Company Name</th>
                <th style={{ padding: '10px', border: '1px solid #ccc', width: '25%' }}>Address</th>
                <th style={{ padding: '10px', border: '1px solid #ccc', width: '10%' }}>Number Of Rigs</th>
                <th style={{ padding: '10px', border: '1px solid #ccc', width: '10%' }}>Number Of Jack Ups</th>
                <th style={{ padding: '10px', border: '1px solid #ccc', width: '10%' }}>Number Of Modu&apos;s</th>
                <th style={{ padding: '10px', border: '1px solid #ccc', width: '15%' }}>Site Url</th>
                <th style={{ padding: '10px', border: '1px solid #ccc', textAlign: 'center', width: '15%' }}>Actions</th>
              </tr>
            </thead>
            <tbody>
              {items && items.length > 0 ? (
                items.map((item: IRigListItem) => {
                  let displayUrl = '';
                  if (item.SiteUrl) {
                    displayUrl = typeof item.SiteUrl === 'object' && item.SiteUrl !== null ? (item.SiteUrl.Url || '') : String(item.SiteUrl);
                  }
                  return (
                    <tr key={item.Id}>
                      <td style={{ padding: '8px', border: '1px solid #ccc' }}>{item.Title}</td>
                      <td style={{ padding: '8px', border: '1px solid #ccc' }}>{item.Address}</td>
                      <td style={{ padding: '8px', border: '1px solid #ccc' }}>{item.NumberOfRigs}</td>
                      <td style={{ padding: '8px', border: '1px solid #ccc' }}>{item.NumberOfJackUps}</td>
                      <td style={{ padding: '8px', border: '1px solid #ccc' }}>{item.NumberOfModus}</td>
                      <td style={{ padding: '8px', border: '1px solid #ccc', wordBreak: 'break-all' }}>
                        {displayUrl ? <a href={displayUrl} target="_blank" rel="noopener noreferrer">{displayUrl}</a> : ''}
                      </td>
                      <td style={{ padding: '8px', border: '1px solid #ccc', textAlign: 'center', whiteSpace: 'nowrap' }}>
                        <button type="button" onClick={() => handleOpenModal('edit', item)} style={{ padding: '4px 8px', marginRight: '5px', cursor: 'pointer' }}>Edit</button>
                        <button type="button" onClick={() => void handleDelete(item.Id)} style={{ padding: '4px 8px', background: '#d9534f', color: '#fff', border: 'none', cursor: 'pointer' }}>Delete</button>
                      </td>
                    </tr>
                  );
                })
              ) : (
                <tr>
                  <td colSpan={7} style={{ padding: '15px', textAlign: 'center' }}>No records found or list is empty. Click &quot;+ New Form&quot; to add.</td>
                </tr>
              )}
            </tbody>
          </table>
        </div>
      )}

      {/* Modal Popup */}
      {isModalOpen && (
        <div style={{ position: 'fixed', top: 0, left: 0, width: '100%', height: '100%', background: 'rgba(0,0,0,0.4)', display: 'flex', justifyContent: 'center', alignItems: 'center', zIndex: 1000 }}>
          <div style={{ background: '#fff', padding: '20px', width: '400px', border: '1px solid #333', boxShadow: '0 2px 10px rgba(0,0,0,0.2)' }}>
            <div style={{ display: 'flex', justifyContent: 'space-between', marginBottom: '15px' }}>
              <h3 style={{ margin: 0 }}>{modalMode === 'add' ? 'Add New Entry' : 'Edit Entry'}</h3>
              <button type="button" onClick={handleCloseModal} style={{ background: 'none', border: 'none', fontSize: '16px', cursor: 'pointer' }}>X</button>
            </div>

            <form onSubmit={(e) => void handleSubmit(e)}>
              <div style={{ marginBottom: '10px' }}>
                <label style={{ display: 'block', fontSize: '12px', fontWeight: 'bold' }}>Company Name</label>
                <input type="text" name="Title" value={formData.Title} onChange={handleChange} required style={{ width: '100%', padding: '6px', boxSizing: 'border-box' }} />
              </div>

              <div style={{ marginBottom: '10px' }}>
                <label style={{ display: 'block', fontSize: '12px', fontWeight: 'bold' }}>Address</label>
                <input type="text" name="Address" value={formData.Address} onChange={handleChange} style={{ width: '100%', padding: '6px', boxSizing: 'border-box' }} />
              </div>

              <div style={{ marginBottom: '10px' }}>
                <label style={{ display: 'block', fontSize: '12px', fontWeight: 'bold' }}>Number Of Rigs</label>
                <input type="number" name="NumberOfRigs" value={formData.NumberOfRigs} onChange={handleChange} style={{ width: '100%', padding: '6px', boxSizing: 'border-box' }} />
              </div>

              <div style={{ marginBottom: '10px' }}>
                <label style={{ display: 'block', fontSize: '12px', fontWeight: 'bold' }}>Number Of Jack Ups</label>
                <input type="number" name="NumberOfJackUps" value={formData.NumberOfJackUps} onChange={handleChange} style={{ width: '100%', padding: '6px', boxSizing: 'border-box' }} />
              </div>

              <div style={{ marginBottom: '10px' }}>
                <label style={{ display: 'block', fontSize: '12px', fontWeight: 'bold' }}>Number Of Modu&apos;s</label>
                <input type="number" name="NumberOfModus" value={formData.NumberOfModus} onChange={handleChange} style={{ width: '100%', padding: '6px', boxSizing: 'border-box' }} />
              </div>

              <div style={{ marginBottom: '15px' }}>
                <label style={{ display: 'block', fontSize: '12px', fontWeight: 'bold' }}>Site Url</label>
                <input type="text" name="SiteUrl" value={formData.SiteUrl} onChange={handleChange} style={{ width: '100%', padding: '6px', boxSizing: 'border-box' }} />
              </div>

              <p style={{ fontSize: '12px', color: status.indexOf('Error') === 0 ? 'red' : 'green', fontWeight: 'bold' }}>{status}</p>

              <div style={{ display: 'flex', justifyContent: 'flex-end', gap: '10px' }}>
                <button type="button" onClick={handleCloseModal} style={{ padding: '6px 12px', cursor: 'pointer' }}>Cancel</button>
                <button type="submit" style={{ padding: '6px 12px', background: '#0078d4', color: '#fff', border: 'none', cursor: 'pointer' }}>Save</button>
              </div>
            </form>
          </div>
        </div>
      )}
    </div>
  );
};

export default CustomListForm;