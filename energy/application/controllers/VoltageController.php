<?php

class VoltageController extends TNA_Controller_Controller
{
    protected $_model_voltage;
  
    public function listAction()
    { 
	$dts = $this->_getParam('dts');
        $page = $this->_getParam('page');
    
        $this->view->page = isset($page) ? $page:1;
 	      if (!isset($dts)) {
	        $dts = date("Y-m-d");
        }
        $this->view->dts = $dts;
        $model_voltage = $this->_getModelVoltage();
  
        $dev = array();
        $result = $model_voltage->fetchDevEntries($dts);
	foreach ($result as $entry){
	  // Zend_Debug::dump($entry,'ddd');
        //   if ($entry["u1"] != 0 or $entry["u2"]!=0 or $entry["u3"] != 0 or $entry["u4"] != 0 or $entry["u5"]!=0 or $entry["u6"] != 0 or
         //      $entry["u7"] != 0 or $entry["u8"]!=0 or $entry["u9"] != 0 or $entry["u10"] != 0 or $entry["u11"]!=0 or $entry["u12"] != 0)
          // {
             $id = $entry["device_id"];
             $dev[$id]["device_id"] = $entry["device_id"];
             $dev[$id]["caption"] = $entry["caption"];
           
             $dev[$id]["u1"] = $entry["u1"];
             $dev[$id]["u2"] = $entry["u2"];
             $dev[$id]["u3"] = $entry["u3"];
             $dev[$id]["u4"] = $entry["u4"];
             $dev[$id]["u5"] = $entry["u5"];
             $dev[$id]["u6"] = $entry["u6"];
             $dev[$id]["u7"] = $entry["u7"];
             $dev[$id]["u8"] = $entry["u8"];
             $dev[$id]["u9"] = $entry["u9"];
             $dev[$id]["u10"] = $entry["u10"];
             $dev[$id]["u11"] = $entry["u11"];
             $dev[$id]["u12"] = $entry["u12"];
             $dev[$id]["u13"] = $entry["u13"];
             $dev[$id]["u14"] = $entry["u14"];
             $dev[$id]["u15"] = $entry["u15"];
             $dev[$id]["u16"] = $entry["u16"];
             $dev[$id]["u17"] = $entry["u17"];
             $dev[$id]["u18"] = $entry["u18"];
             $dev[$id]["u19"] = $entry["u19"];
             $dev[$id]["u20"] = $entry["u20"];
             $dev[$id]["u21"] = $entry["u21"];
             $dev[$id]["u22"] = $entry["u22"];
             $dev[$id]["u23"] = $entry["u23"];
             $dev[$id]["u24"] = $entry["u24"];
             $dev[$id]["u25"] = $entry["u25"];
             $dev[$id]["u26"] = $entry["u26"];
             $dev[$id]["u27"] = $entry["u27"];
             $dev[$id]["u28"] = $entry["u28"];
             $dev[$id]["u29"] = $entry["u29"];
             $dev[$id]["u30"] = $entry["u30"];
             $dev[$id]["u31"] = $entry["u31"];
             $dev[$id]["u32"] = $entry["u32"];
             $dev[$id]["u33"] = $entry["u33"];
             $dev[$id]["u34"] = $entry["u34"];
             $dev[$id]["u35"] = $entry["u35"];
             $dev[$id]["u36"] = $entry["u36"];
             $dev[$id]["u37"] = $entry["u37"];
             $dev[$id]["u38"] = $entry["u38"];
             $dev[$id]["u39"] = $entry["u39"];
             $dev[$id]["u40"] = $entry["u40"];
             $dev[$id]["u41"] = $entry["u41"];
             $dev[$id]["u42"] = $entry["u42"];
             $dev[$id]["u43"] = $entry["u43"];
             $dev[$id]["u44"] = $entry["u44"];
             $dev[$id]["u45"] = $entry["u45"];
             $dev[$id]["u46"] = $entry["u46"];
             $dev[$id]["u47"] = $entry["u47"];
             $dev[$id]["u48"] = $entry["u48"];     
         //  }
  
        }
        //Zend_Debug::dump($dev,'ddd'); 
	$paginator = Zend_Paginator::factory($dev);
	$paginator->setCurrentPageNumber($this->_getParam('page'));
        $paginator->setItemCountPerPage(20);
        $this->view->paginator = $paginator;  
    }
  
    protected function _getModelVoltage()
    {
        if (null === $this->_model_voltage) {
            require_once APPLICATION_PATH . '/models/Voltage.php';
            $this->_model_voltage = new Model_Voltage();
        }
        return $this->_model_voltage;
    }
   

}
